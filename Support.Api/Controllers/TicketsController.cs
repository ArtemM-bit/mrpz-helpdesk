using System.ComponentModel.DataAnnotations;
using System.Data.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Services;

namespace Support.Api.Controllers;

// Приймає HTTP-запити до заявок і перетворює результати сервісів на відповіді API.
[ApiController] // атрибут що визначає що клас є api контролером
[Route("api/tickets")]
public sealed class TicketsController(
    ITicketCreationService ticketCreationService,
    ITicketRepository ticketRepository,
    ITicketAssignmentService ticketAssignmentService,
    ITicketStatusService ticketStatusService,
    ITicketCommentService ticketCommentService,
    ITicketDeadlineService ticketDeadlineService,
    IClock? clock = null) : ControllerBase
{
    // Створює нову заявку та повертає помилки за полями або 201 Created із посиланням на нову заявку.
    [HttpPost] // атрибут, що вказує що метод Create() повинен викликатися при отриманні HTTP-запиту POST
    [ProducesResponseType(typeof(TicketResponse), StatusCodes.Status201Created)] // який HTTP-код може повернути
    [ProducesResponseType(typeof(Dictionary<string, string[]>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Create(
        [FromBody] CreateTicketRequest request, // .Net Core автоматично перетворює JSON в об'єкт классу CreateTicketRequest
        CancellationToken cancellationToken)
    {
        try
        {
            // request містить дані з JSON. Сервіс перевіряє їх і зберігає заявку, якщо вони коректні.
            // Якщо операція ще триває, await призупиняє цей метод без блокування потоку.
            // cancellationToken передає сервісу й БД сигнал, якщо HTTP-запит скасовано.
            // Після await у result типу CreateTicketResult є створена заявка або помилки за полями.
            var result = await ticketCreationService.CreateAsync(request, cancellationToken);
            if (!result.IsValid)
            {
                return BadRequest(result.Errors);
            }

            // Після перевірки IsValid сервіс гарантує наявність Ticket. Оператор ! повідомляє про це компілятору.
            var ticket = result.Ticket!;
            // Created додає адресу заявки в заголовок Location і повертає її дані з кодом 201.
            return Created($"/api/tickets/{ticket.Id}", ticket);
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            return Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "Не вдалося зберегти заявку.");
        }
    }

    /// <summary>Шукає заявки за необов'язковими фільтрами та повертає їх у заданому порядку.</summary>
    /// <remarks>
    /// Різні фільтри комбінуються через AND. Пошуковий текст шукається без урахування регістру
    /// в заголовку або описі (OR); значення, що складається лише з пробілів, ігнорується.
    /// За замовчуванням заявки сортуються за датою створення за спаданням.
    /// </remarks>
    /// <param name="request">Необов'язкові параметри пошуку: search, categoryId, priority, status, assigneeId, sortDirection і limit.</param>
    /// <param name="cancellationToken">Токен скасування запиту.</param>
    /// <response code="200">Список заявок, що відповідають фільтрам; якщо збігів немає, повертається порожній масив.</response>
    /// <response code="400">Параметр невалідний; відповідь містить опис помилки для кожного некоректного поля.</response>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<TicketResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<TicketResponse>>> Search(
        [FromQuery] TicketSearchRequest? request,
        CancellationToken cancellationToken)
    {
        var search = request ?? new TicketSearchRequest();
        var validationResults = new List<ValidationResult>();
        if (!Validator.TryValidateObject(
            search,
            new ValidationContext(search),
            validationResults,
            validateAllProperties: true))
        {
            // Групуємо повідомлення за полями, щоб клієнт міг показати їх біля відповідних параметрів.
            var errors = validationResults
                .SelectMany(result => result.MemberNames
                    .DefaultIfEmpty(nameof(TicketSearchRequest))
                    .Select(member => new
                    {
                        Member = member,
                        Message = result.ErrorMessage ?? "Значення некоректне."
                    }))
                .GroupBy(error => error.Member)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(error => error.Message).ToArray());
            return BadRequest(new ValidationProblemDetails(errors));
        }

        // Порожній пошук вимикає текстовий фільтр, а типовий напрям сортування — від нових до старих заявок.
        var normalized = search with
        {
            Search = string.IsNullOrWhiteSpace(search.Search) ? null : search.Search.Trim(),
            SortDirection = string.IsNullOrWhiteSpace(search.SortDirection)
                ? "desc"
                : search.SortDirection.Trim().ToLowerInvariant()
        };
        // Репозиторій виконує запит до БД за підготовленими фільтрами. ToResponse формує дані для клієнта.
        var tickets = await ticketRepository.SearchAsync(normalized, cancellationToken);
        return Ok(tickets.Select(ticket => ticket.ToResponse()).ToList());
    }

    // Повертає активні заявки, термін виконання яких уже минув.
    [HttpGet("overdue")]
    [ProducesResponseType(typeof(IReadOnlyList<TicketResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TicketResponse>>> GetOverdue(
        CancellationToken cancellationToken)
    {
        // Використовуємо один момент часу і для відбору, і для ознаки IsOverdue у відповіді.
        var now = (clock?.UtcNow ?? DateTimeOffset.UtcNow).ToUniversalTime();
        // Передаємо репозиторію UTC-момент, за яким БД відбирає прострочені заявки.
        var tickets = await ticketRepository.GetOverdueAsync(now, cancellationToken);
        var responses = tickets
            .Select(ticket => ticket.ToResponse(now))
            .ToList();

        return Ok(responses);
    }

    // Повертає заявку за UUID або 404, якщо її немає.
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(TicketResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        // Якщо репозиторій повернув null, відповідаємо 404. Інакше перетворюємо запис на TicketResponse.
        var ticket = await ticketRepository.GetByIdAsync(id, cancellationToken);
        return ticket is null ? NotFound() : Ok(ticket.ToResponse());
    }

    // Передає новий термін сервісу й повертає окремі HTTP-коди для невалідної дати, відсутньої заявки та конфлікту статусу.
    [HttpPatch("{id:guid}/deadline")]
    [ProducesResponseType(typeof(TicketResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Dictionary<string, string[]>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<TicketResponse>> UpdateDeadline(
        Guid id,
        [FromBody] UpdateDeadlineRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            // id надходить із URL, а дата — з request. Сервіс повертає оновлену заявку або код помилки.
            // switch перетворює цей код на HTTP-відповідь. Для невалідної дати додаємо помилки поля DueAt.
            var result = await ticketDeadlineService.UpdateAsync(id, request, cancellationToken);
            return result.Error switch
            {
                TicketDeadlineError.InvalidDueAt => BadRequest(result.Errors),
                TicketDeadlineError.TicketNotFound => NotFound(),
                TicketDeadlineError.InvalidStatus => Conflict(),
                _ => Ok(result.Ticket)
            };
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            return Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "Не вдалося зберегти заявку.");
        }
    }

    // Призначає відповідального за заявку й відображає помилки сервісу відповідними HTTP-кодами.
    [HttpPatch("{id:guid}/assignee")]
    [ProducesResponseType(typeof(TicketResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<TicketResponse>> Assign(
        Guid id,
        [FromBody] AssignTicketRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            // Сервіс отримує ID заявки й працівника з request.AssigneeId. result.Error визначає HTTP-код відповіді.
            var result = await ticketAssignmentService.AssignAsync(id, request, cancellationToken);
            return result.Error switch
            {
                TicketAssignmentError.TicketNotFound => NotFound(),
                TicketAssignmentError.InvalidAssignee => BadRequest(),
                TicketAssignmentError.TicketClosed => Conflict(),
                _ => Ok(result.Ticket)
            };
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            return Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "Не вдалося зберегти заявку.");
        }
    }

    /// <summary>Змінює пріоритет незакритої заявки.</summary>
    /// <param name="id">UUID заявки.</param>
    /// <param name="request">Обов’язковий числовий код нового пріоритету від 0 до 3.</param>
    /// <param name="ticketPriorityService">Сервіс зміни пріоритету.</param>
    /// <param name="cancellationToken">Токен скасування запиту.</param>
    /// <response code="200">Повертає оновлену заявку.</response>
    /// <response code="400">Поле priority відсутнє або має некоректне значення.</response>
    /// <response code="404">Заявку не знайдено.</response>
    /// <response code="409">Заявку закрито.</response>
    [HttpPatch("{id:guid}/priority")]
    [ProducesResponseType(typeof(TicketResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<TicketResponse>> ChangePriority(
        Guid id,
        [FromBody] ChangeTicketPriorityRequest request,
        [FromServices] ITicketPriorityService ticketPriorityService,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await ticketPriorityService.ChangePriorityAsync(id, request, cancellationToken);
            return result.Error switch
            {
                TicketPriorityError.InvalidPriority => BadRequest(),
                TicketPriorityError.TicketNotFound => NotFound(),
                TicketPriorityError.TicketClosed => Conflict(),
                _ => Ok(result.Ticket)
            };
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            return Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "Не вдалося зберегти заявку.");
        }
    }

    // Обробляє зміну статусу. Заборонений перехід і відсутність відповідального для початку роботи дають 409.
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(TicketResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<TicketResponse>> ChangeStatus(
        Guid id,
        [FromBody] ChangeTicketStatusRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            // Передаємо бажаний статус у сервіс. Різні порушення правил переходу можуть дати однаковий код 409.
            var result = await ticketStatusService.ChangeStatusAsync(id, request, cancellationToken);
            return result.Error switch
            {
                TicketStatusError.InvalidStatus => BadRequest(),
                TicketStatusError.TicketNotFound => NotFound(),
                TicketStatusError.InvalidTransition or TicketStatusError.AssigneeRequired => Conflict(),
                _ => Ok(result.Ticket)
            };
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            return Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "Не вдалося зберегти заявку.");
        }
    }

    // Додає коментар від поточного користувача. Location вказує на колекцію коментарів заявки.
    [HttpPost("{id:guid}/comments")]
    [ProducesResponseType(typeof(TicketCommentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<TicketCommentResponse>> CreateComment(
        Guid id,
        [FromBody] CreateCommentRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            // Передаємо ID заявки й текст. Сервіс сам визначає автора, а result.Comment містить збережений коментар.
            var result = await ticketCommentService.CreateAsync(id, request, cancellationToken);
            return result.Error switch
            {
                TicketCommentError.InvalidText => BadRequest(),
                TicketCommentError.TicketNotFound or TicketCommentError.AuthorNotFound => NotFound(),
                TicketCommentError.TicketClosed => Conflict(),
                _ => Created($"/api/tickets/{id}/comments", result.Comment)
            };
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            return Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "Не вдалося зберегти коментар.");
        }
    }

    // Повертає коментарі у порядку репозиторію. За відсутності записів тіло відповіді — порожній масив.
    [HttpGet("{id:guid}/comments")]
    [ProducesResponseType(typeof(IReadOnlyList<TicketCommentResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TicketCommentResponse>>> GetComments(
        Guid id,
        CancellationToken cancellationToken)
    {
        // Отримуємо записи з БД і перетворюємо їх на DTO, які містять лише поля відповіді API.
        var comments = await ticketRepository.GetCommentsByTicketIdAsync(id, cancellationToken);
        var response = comments
            .Select(comment => new TicketCommentResponse(
                comment.Id,
                comment.Text,
                comment.AuthorId,
                comment.CreatedAt))
            .ToList();

        return Ok(response);
    }
}
