using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Support.Api.Controllers;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;
using Support.Api.Services;

namespace Support.UnitTests;

// Перевіряє маршрути, HTTP-коди, тіло відповіді та передачу параметрів сервісам.
public sealed class TicketsControllerTests
{
    // Перевіряє базовий маршрут api/tickets та HTTP-атрибути його дій.
    [Fact]
    public void Create_HasPostRouteAtApiTickets()
    {
        var controllerRoute = typeof(TicketsController).GetCustomAttribute<RouteAttribute>();
        var createMethod = typeof(TicketsController).GetMethod(nameof(TicketsController.Create));
        var searchMethod = typeof(TicketsController).GetMethod(nameof(TicketsController.Search));
        var getByIdMethod = typeof(TicketsController).GetMethod(nameof(TicketsController.GetById));
        var assignMethod = typeof(TicketsController).GetMethod(nameof(TicketsController.Assign));
        var deadlineMethod = typeof(TicketsController).GetMethod(nameof(TicketsController.UpdateDeadline));
        var changeStatusMethod = typeof(TicketsController).GetMethod(nameof(TicketsController.ChangeStatus));
        var changePriorityMethod = typeof(TicketsController).GetMethod(nameof(TicketsController.ChangePriority));
        var createCommentMethod = typeof(TicketsController).GetMethod(nameof(TicketsController.CreateComment));
        var getCommentsMethod = typeof(TicketsController).GetMethod(nameof(TicketsController.GetComments));

        Assert.Equal("api/tickets", controllerRoute?.Template);
        Assert.NotNull(createMethod);
        Assert.NotNull(createMethod.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(searchMethod);
        Assert.NotNull(searchMethod.GetCustomAttribute<HttpGetAttribute>());
        Assert.NotNull(getByIdMethod);
        Assert.Equal("{id:guid}", getByIdMethod.GetCustomAttribute<HttpGetAttribute>()?.Template);
        Assert.NotNull(assignMethod);
        Assert.Equal("{id:guid}/assignee", assignMethod.GetCustomAttribute<HttpPatchAttribute>()?.Template);
        Assert.NotNull(deadlineMethod);
        Assert.Equal("{id:guid}/deadline", deadlineMethod.GetCustomAttribute<HttpPatchAttribute>()?.Template);
        Assert.NotNull(changeStatusMethod);
        Assert.Equal("{id:guid}/status", changeStatusMethod.GetCustomAttribute<HttpPatchAttribute>()?.Template);
        Assert.NotNull(changePriorityMethod);
        Assert.Equal("{id:guid}/priority", changePriorityMethod.GetCustomAttribute<HttpPatchAttribute>()?.Template);
        Assert.NotNull(createCommentMethod);
        Assert.Equal("{id:guid}/comments", createCommentMethod.GetCustomAttribute<HttpPostAttribute>()?.Template);
        Assert.NotNull(getCommentsMethod);
        Assert.Equal("{id:guid}/comments", getCommentsMethod.GetCustomAttribute<HttpGetAttribute>()?.Template);
    }

    // Успішне створення дає 201, тіло заявки та Location із її ID.
    [Fact]
    public async Task Create_ValidRequest_Returns201WithTicketAndLocation()
    {
        var ticket = CreateResponse();
        var controller = new TicketsController(new StubTicketCreationService(
            _ => Task.FromResult(new CreateTicketResult(ticket, EmptyErrors()))),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService());

        var actionResult = await controller.Create(ValidRequest(), CancellationToken.None);

        // Виклик методу напряму дає об’єкт результату MVC. У ньому перевіряємо код 201, Location і тіло відповіді.
        var created = Assert.IsType<CreatedResult>(actionResult);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        Assert.Equal($"/api/tickets/{ticket.Id}", created.Location);
        Assert.Same(ticket, created.Value);
    }

    // Невалідний запит дає 400 зі словником помилок полів.
    [Fact]
    public async Task Create_InvalidRequest_Returns400WithFieldErrors()
    {
        var errors = new Dictionary<string, string[]>
        {
            [nameof(CreateTicketRequest.Title)] = ["Title is required."]
        };
        var controller = new TicketsController(new StubTicketCreationService(
            _ => Task.FromResult(new CreateTicketResult(null, errors))),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService());

        var actionResult = await controller.Create(ValidRequest(), CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
        Assert.Same(errors, badRequest.Value);
    }

    // Помилка запису дає безпечну HTTP-відповідь без деталей винятку.
    [Fact]
    public async Task Create_StorageFailure_ReturnsSafeNon201Response()
    {
        const string privateDatabaseDetails = "private database connection details";
        var controller = new TicketsController(new StubTicketCreationService(
            _ => Task.FromException<CreateTicketResult>(new DbUpdateException(privateDatabaseDetails))),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService());

        var actionResult = await controller.Create(ValidRequest(), CancellationToken.None);

        var error = Assert.IsType<ObjectResult>(actionResult);
        Assert.Equal(StatusCodes.Status500InternalServerError, error.StatusCode);
        Assert.NotEqual(StatusCodes.Status201Created, error.StatusCode);
        Assert.DoesNotContain(privateDatabaseDetails, JsonSerializer.Serialize(error.Value));
    }

    // Відома заявка повертається в HTTP 200 у формі TicketResponse.
    [Fact]
    public async Task GetById_ExistingTicket_Returns200WithTicketResponse()
    {
        var ticket = CreateResponse();
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(_ => Task.FromResult<Ticket?>(new Ticket
            {
                Id = ticket.Id,
                Title = ticket.Title,
                Description = ticket.Description,
                CategoryId = ticket.CategoryId,
                Priority = ticket.Priority,
                Status = ticket.Status,
                CreatedAt = ticket.CreatedAt
            })),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService());

        var result = await controller.GetById(ticket.Id, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<TicketResponse>(ok.Value);
        Assert.Equal(ticket, response);
    }

    // Відсутність прострочених заявок дає 200 з порожнім масивом.
    [Fact]
    public async Task GetOverdue_NoMatches_Returns200WithEmptyList()
    {
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(getOverdueAsync: _ => Task.FromResult<IReadOnlyList<Ticket>>([])),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService());

        var result = await controller.GetOverdue(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<TicketResponse>>(ok.Value));
    }

    // У відповіді для простроченої заявки є збережений термін та ознака IsOverdue.
    [Fact]
    public async Task GetOverdue_Matches_ReturnsMappedResponses()
    {
        var overdue = new Ticket
        {
            Id = Guid.NewGuid(),
            Title = "Прострочена",
            Description = "Опис",
            CategoryId = 1,
            Priority = Priority.High,
            Status = Status.InProgress,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-2),
            DueAt = DateTimeOffset.UtcNow.AddDays(-1)
        };
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(getOverdueAsync: _ => Task.FromResult<IReadOnlyList<Ticket>>( [overdue])),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService());

        var result = await controller.GetOverdue(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var responses = Assert.IsAssignableFrom<IReadOnlyList<TicketResponse>>(ok.Value);
        var response = Assert.Single(responses);
        Assert.True(response.IsOverdue);
        Assert.Equal(overdue.DueAt, response.DueAt);
    }

    // Відсутня заявка за переданим ID дає 404.
    [Fact]
    public async Task GetById_MissingTicket_Returns404()
    {
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(_ => Task.FromResult<Ticket?>(null)),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService());

        var result = await controller.GetById(Guid.NewGuid(), CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    // Контролер передає нормалізовані фільтри й повертає заявки, отримані від репозиторію.
    [Fact]
    public async Task Search_ValidFilters_PassesFiltersToStorageAndReturnsExpectedIds()
    {
        var expectedIds = new[]
        {
            Guid.Parse("00000000-0000-0000-0000-000000000001"),
            Guid.Parse("00000000-0000-0000-0000-000000000002")
        };
        TicketSearchRequest? receivedRequest = null;
        var repository = new StubTicketRepository(searchAsync: request =>
        {
            receivedRequest = request;
            return Task.FromResult<IReadOnlyList<Ticket>>(expectedIds.Select(id => new Ticket
            {
                Id = id,
                Title = "TDD",
                Description = "Test description",
                CategoryId = 1,
                Priority = Priority.High,
                Status = Status.New,
                CreatedAt = DateTimeOffset.UnixEpoch
            }).ToArray());
        });
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            repository,
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService());

        var result = await controller.Search(
            new TicketSearchRequest(
                Search: " TDD ",
                CategoryId: 1,
                Priority: Priority.High,
                Status: Status.New,
                AssigneeId: 2,
                SortDirection: " ASC ",
                Limit: 5),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var tickets = Assert.IsAssignableFrom<IReadOnlyList<TicketResponse>>(ok.Value);
        Assert.Equal(expectedIds, tickets.Select(ticket => ticket.Id));
        Assert.Equal(2, tickets.Count);
        Assert.Equal(Status.New, receivedRequest?.Status);
        Assert.Equal(Priority.High, receivedRequest?.Priority);
        Assert.Equal(1, receivedRequest?.CategoryId);
        Assert.Equal(2, receivedRequest?.AssigneeId);
        Assert.Equal("asc", receivedRequest?.SortDirection);
        Assert.Equal("TDD", receivedRequest?.Search);
        Assert.Equal(5, receivedRequest?.Limit);
    }

    // Некоректні параметри пошуку завершують запит із 400 до звернення в репозиторій.
    [Fact]
    public async Task Search_InvalidSortDirection_Returns400WithoutReadingStorage()
    {
        var repositoryCalled = false;
        var repository = new StubTicketRepository(searchAsync: _ =>
        {
            repositoryCalled = true;
            return Task.FromResult<IReadOnlyList<Ticket>>([]);
        });
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            repository,
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService());

        var result = await controller.Search(
            new TicketSearchRequest(
                CategoryId: 0,
                Priority: (Priority)99,
                Status: (Status)99,
                AssigneeId: -1,
                SortDirection: "invalid"),
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var problem = Assert.IsType<ValidationProblemDetails>(badRequest.Value);
        Assert.Contains(nameof(TicketSearchRequest.CategoryId), problem.Errors.Keys);
        Assert.Contains(nameof(TicketSearchRequest.AssigneeId), problem.Errors.Keys);
        Assert.Contains(nameof(TicketSearchRequest.Priority), problem.Errors.Keys);
        Assert.Contains(nameof(TicketSearchRequest.Status), problem.Errors.Keys);
        Assert.Contains(nameof(TicketSearchRequest.SortDirection), problem.Errors.Keys);
        Assert.False(repositoryCalled);
    }

    // Конфлікт OnlyUnassigned та AssigneeId повертає 400 з поясненням до читання сховища.
    [Fact]
    public async Task Search_OnlyUnassignedWithAssigneeId_Returns400WithoutReadingStorage()
    {
        var repositoryCalled = false;
        var repository = new StubTicketRepository(searchAsync: _ =>
        {
            repositoryCalled = true;
            return Task.FromResult<IReadOnlyList<Ticket>>([]);
        });
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            repository,
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService());

        var result = await controller.Search(
            new TicketSearchRequest(AssigneeId: 2, OnlyUnassigned: true),
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var problem = Assert.IsType<ValidationProblemDetails>(badRequest.Value);
        Assert.Contains(nameof(TicketSearchRequest.OnlyUnassigned), problem.Errors.Keys);
        Assert.Contains("AssigneeId", problem.Errors[nameof(TicketSearchRequest.OnlyUnassigned)][0]);
        Assert.False(repositoryCalled);
    }

    // Limit поза діапазоном 1–100 дає 400 і не запускає пошук у сховищі.
    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task Search_InvalidLimit_Returns400WithoutReadingStorage(int limit)
    {
        var repositoryCalled = false;
        var repository = new StubTicketRepository(searchAsync: _ =>
        {
            repositoryCalled = true;
            return Task.FromResult<IReadOnlyList<Ticket>>([]);
        });
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            repository,
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService());

        var result = await controller.Search(
            new TicketSearchRequest(Limit: limit),
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var problem = Assert.IsType<ValidationProblemDetails>(badRequest.Value);
        Assert.Contains(nameof(TicketSearchRequest.Limit), problem.Errors.Keys);
        Assert.False(repositoryCalled);
    }

    // Успішне призначення дає 200 із заявкою та новим відповідальним.
    [Fact]
    public async Task Assign_ValidRequest_Returns200WithUpdatedTicket()
    {
        var response = CreateResponse() with { AssigneeId = 2, Status = Status.InProgress };
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => Task.FromResult(
                new TicketAssignmentResult(response, TicketAssignmentError.None))),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService());

        var result = await controller.Assign(response.Id, new AssignTicketRequest(2), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
        Assert.Equal(response, ok.Value);
    }

    // Успішна зміна терміну дає 200 із відповіддю сервісу.
    [Fact]
    public async Task UpdateDeadline_ValidRequest_Returns200WithUpdatedTicket()
    {
        var response = CreateResponse() with
        {
            DueAt = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero),
            IsOverdue = false
        };
        var request = new UpdateDeadlineRequest { DueAt = "2026-12-01T10:00:00Z" };
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            new StubTicketDeadlineService((_, _) => Task.FromResult(
                new TicketDeadlineResult(response, TicketDeadlineError.None, EmptyErrors()))));

        var result = await controller.UpdateDeadline(response.Id, request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
        Assert.Equal(response, ok.Value);
    }

    // Помилки дати, відсутньої заявки й статусу перетворюються на відповідні HTTP-коди.
    [Theory]
    [InlineData(TicketDeadlineError.InvalidDueAt, StatusCodes.Status400BadRequest)]
    [InlineData(TicketDeadlineError.TicketNotFound, StatusCodes.Status404NotFound)]
    [InlineData(TicketDeadlineError.InvalidStatus, StatusCodes.Status409Conflict)]
    public async Task UpdateDeadline_FailedOperation_ReturnsMappedStatus(
        TicketDeadlineError deadlineError,
        int expectedStatus)
    {
        var errors = deadlineError == TicketDeadlineError.InvalidDueAt
            ? new Dictionary<string, string[]> { [nameof(UpdateDeadlineRequest.DueAt)] = ["Invalid due date."] }
            : EmptyErrors();
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            new StubTicketDeadlineService((_, _) => Task.FromResult(
                new TicketDeadlineResult(null, deadlineError, errors))));

        var result = await controller.UpdateDeadline(
            Guid.NewGuid(), new UpdateDeadlineRequest { DueAt = "invalid" }, CancellationToken.None);

        if (deadlineError == TicketDeadlineError.InvalidDueAt)
        {
            var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
            Assert.Equal(expectedStatus, badRequest.StatusCode);
            Assert.Contains(nameof(UpdateDeadlineRequest.DueAt),
                Assert.IsAssignableFrom<IReadOnlyDictionary<string, string[]>>(badRequest.Value).Keys);
        }
        else if (deadlineError == TicketDeadlineError.TicketNotFound)
        {
            Assert.IsType<NotFoundResult>(result.Result);
        }
        else
        {
            var conflict = Assert.IsType<ConflictResult>(result.Result);
            Assert.Equal(StatusCodes.Status409Conflict, conflict.StatusCode);
        }
    }

    // Помилка запису терміну приховує внутрішні подробиці бази даних.
    [Fact]
    public async Task UpdateDeadline_StorageFailure_ReturnsSafeNon200Response()
    {
        const string privateDatabaseDetails = "private database connection details";
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            new StubTicketDeadlineService((_, _) =>
                Task.FromException<TicketDeadlineResult>(new DbUpdateException(privateDatabaseDetails))));

        var result = await controller.UpdateDeadline(
            Guid.NewGuid(), new UpdateDeadlineRequest { DueAt = "2026-12-01T10:00:00Z" }, CancellationToken.None);

        var error = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status500InternalServerError, error.StatusCode);
        Assert.DoesNotContain(privateDatabaseDetails, JsonSerializer.Serialize(error.Value));
    }

    // Створений коментар дає 201 із тілом коментаря та URL колекції.
    [Fact]
    public async Task CreateComment_ValidRequest_Returns201WithCommentAndLocation()
    {
        var comment = new TicketCommentResponse(Guid.NewGuid(), "Коментар", 1, DateTimeOffset.UtcNow);
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            new StubTicketCommentService((_, _) => Task.FromResult(
                new TicketCommentResult(comment, TicketCommentError.None))),
            UnusedDeadlineService());

        var ticketId = Guid.NewGuid();
        var result = await controller.CreateComment(ticketId, new CreateCommentRequest(comment.Text), CancellationToken.None);

        var created = Assert.IsType<CreatedResult>(result.Result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        Assert.Equal($"/api/tickets/{ticketId}/comments", created.Location);
        Assert.Equal(comment, created.Value);
    }

    // Контролер перетворює відмови сервісу коментарів на 400, 404 або 409.
    [Theory]
    [InlineData(TicketCommentError.InvalidText, StatusCodes.Status400BadRequest)]
    [InlineData(TicketCommentError.TicketNotFound, StatusCodes.Status404NotFound)]
    [InlineData(TicketCommentError.AuthorNotFound, StatusCodes.Status404NotFound)]
    [InlineData(TicketCommentError.TicketClosed, StatusCodes.Status409Conflict)]
    public async Task CreateComment_FailedOperation_ReturnsMappedStatus(
        TicketCommentError commentError,
        int expectedStatus)
    {
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            new StubTicketCommentService((_, _) => Task.FromResult(
                new TicketCommentResult(null, commentError))),
            UnusedDeadlineService());

        var result = await controller.CreateComment(
            Guid.NewGuid(),
            new CreateCommentRequest("Коментар"),
            CancellationToken.None);

        var status = result.Result switch
        {
            ObjectResult objectResult => objectResult.StatusCode,
            StatusCodeResult statusCodeResult => statusCodeResult.StatusCode,
            _ => null
        };
        Assert.Equal(expectedStatus, status);
    }

    // Заявка без коментарів дає 200 з порожнім масивом.
    [Fact]
    public async Task GetComments_NoComments_Returns200WithEmptyList()
    {
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService());

        var result = await controller.GetComments(Guid.NewGuid(), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<TicketCommentResponse>>(ok.Value));
    }

    // Помилки призначення дають відповідні 400, 404 або 409.
    [Theory]
    [InlineData(TicketAssignmentError.TicketNotFound, StatusCodes.Status404NotFound)]
    [InlineData(TicketAssignmentError.InvalidAssignee, StatusCodes.Status400BadRequest)]
    [InlineData(TicketAssignmentError.TicketClosed, StatusCodes.Status409Conflict)]
    public async Task Assign_FailedOperation_ReturnsMappedStatus(
        TicketAssignmentError assignmentError,
        int expectedStatus)
    {
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => Task.FromResult(
                new TicketAssignmentResult(null, assignmentError))),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService());

        var result = await controller.Assign(Guid.NewGuid(), new AssignTicketRequest(2), CancellationToken.None);

        var status = result.Result switch
        {
            ObjectResult objectResult => objectResult.StatusCode,
            StatusCodeResult statusCodeResult => statusCodeResult.StatusCode,
            _ => null
        };
        Assert.Equal(expectedStatus, status);
    }

    // Успішний перехід дає 200 із новим статусом заявки.
    [Fact]
    public async Task ChangeStatus_ValidRequest_Returns200WithUpdatedTicket()
    {
        var response = CreateResponse() with { Status = Status.InProgress, AssigneeId = 2 };
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            new StubTicketStatusService((_, _) => Task.FromResult(
                new TicketStatusResult(response, TicketStatusError.None))),
            UnusedCommentService(),
            UnusedDeadlineService());

        var result = await controller.ChangeStatus(
            response.Id,
            new ChangeTicketStatusRequest(Status.InProgress),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
        Assert.Equal(response, ok.Value);
    }

    // Контролер відображає помилки переходу на 400, 404 або 409.
    [Theory]
    [InlineData(TicketStatusError.InvalidStatus, StatusCodes.Status400BadRequest)]
    [InlineData(TicketStatusError.TicketNotFound, StatusCodes.Status404NotFound)]
    [InlineData(TicketStatusError.InvalidTransition, StatusCodes.Status409Conflict)]
    [InlineData(TicketStatusError.AssigneeRequired, StatusCodes.Status409Conflict)]
    public async Task ChangeStatus_FailedOperation_ReturnsMappedStatus(
        TicketStatusError statusError,
        int expectedStatus)
    {
        var controller = new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            new StubTicketStatusService((_, _) => Task.FromResult(
                new TicketStatusResult(null, statusError))),
            UnusedCommentService(),
            UnusedDeadlineService());

        var result = await controller.ChangeStatus(
            Guid.NewGuid(),
            new ChangeTicketStatusRequest(Status.InProgress),
            CancellationToken.None);

        var status = result.Result switch
        {
            ObjectResult objectResult => objectResult.StatusCode,
            StatusCodeResult statusCodeResult => statusCodeResult.StatusCode,
            _ => null
        };
        Assert.Equal(expectedStatus, status);
    }

    [Fact]
    public async Task ChangePriority_ValidRequest_Returns200WithUpdatedTicket()
    {
        var response = CreateResponse() with { Priority = Priority.Critical };
        var result = await new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService()).ChangePriority(
                response.Id,
                new ChangeTicketPriorityRequest { Priority = (int)Priority.Critical },
                new StubTicketPriorityService((_, _) => Task.FromResult(
                    new TicketPriorityResult(response, TicketPriorityError.None))),
                CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
        Assert.Equal(response, ok.Value);
    }

    [Theory]
    [InlineData(TicketPriorityError.InvalidPriority, StatusCodes.Status400BadRequest)]
    [InlineData(TicketPriorityError.TicketNotFound, StatusCodes.Status404NotFound)]
    [InlineData(TicketPriorityError.TicketClosed, StatusCodes.Status409Conflict)]
    public async Task ChangePriority_FailedOperation_ReturnsMappedStatus(
        TicketPriorityError priorityError,
        int expectedStatus)
    {
        var result = await new TicketsController(
            new StubTicketCreationService(_ => throw new InvalidOperationException()),
            new StubTicketRepository(),
            new StubTicketAssignmentService(_ => throw new InvalidOperationException()),
            UnusedStatusService(),
            UnusedCommentService(),
            UnusedDeadlineService()).ChangePriority(
                Guid.NewGuid(),
                new ChangeTicketPriorityRequest { Priority = (int)Priority.High },
                new StubTicketPriorityService((_, _) => Task.FromResult(
                    new TicketPriorityResult(null, priorityError))),
                CancellationToken.None);

        var status = result.Result switch
        {
            ObjectResult objectResult => objectResult.StatusCode,
            StatusCodeResult statusCodeResult => statusCodeResult.StatusCode,
            _ => null
        };
        Assert.Equal(expectedStatus, status);
    }

    // Створює стандартний запит для тестів контролера.
    private static CreateTicketRequest ValidRequest() => new()
    {
        Title = "Printer issue",
        Description = "The printer is not working.",
        CategoryId = 1,
        Priority = Priority.High
    };

    // Готує типову відповідь, яку повертають підміни сервісів.
    private static TicketResponse CreateResponse() => new(
        Guid.NewGuid(),
        "Printer issue",
        "The printer is not working.",
        1,
        Priority.High,
        Status.New,
        DateTimeOffset.UtcNow,
        null,
        null,
        null,
        false);

    // Формує порожній набір помилок для успішних або загальних результатів.
    private static IReadOnlyDictionary<string, string[]> EmptyErrors() =>
        new Dictionary<string, string[]>();

    // Підміна статусів для сценаріїв, у яких змінювати статус не потрібно.
    private static StubTicketStatusService UnusedStatusService() =>
        new((_, _) => throw new InvalidOperationException());

    // Підміна коментарів для сценаріїв, які перевіряють інший маршрут.
    private static StubTicketCommentService UnusedCommentService() =>
        new((_, _) => throw new InvalidOperationException());

    // Підміна термінів для сценаріїв, які перевіряють інший маршрут.
    private static StubTicketDeadlineService UnusedDeadlineService() =>
        new((_, _) => throw new InvalidOperationException());

    // Делегує створення функції, заданій конкретним тестом.
    private sealed class StubTicketCreationService(
        Func<CreateTicketRequest, Task<CreateTicketResult>> createAsync) : ITicketCreationService
    {
        // Передає запит на створення заявки у функцію, задану тестом.
        public Task<CreateTicketResult> CreateAsync(
            CreateTicketRequest request,
            CancellationToken cancellationToken = default) => createAsync(request);
    }

    // Подає підготовлені заявки, результати пошуку й коментарі без бази даних.
    private sealed class StubTicketRepository(
        Func<Guid, Task<Ticket?>>? getByIdAsync = null,
        Func<TicketSearchRequest, Task<IReadOnlyList<Ticket>>>? searchAsync = null,
        Func<DateTimeOffset, Task<IReadOnlyList<Ticket>>>? getOverdueAsync = null) : ITicketRepository
    {
        // Імітує додавання заявки без запису в базу.
        public Task AddAsync(Ticket ticket, CancellationToken cancellationToken = default) => Task.CompletedTask;

        // Викликає задану тестом функцію читання або повертає null.
        public Task<Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            getByIdAsync?.Invoke(id) ?? Task.FromResult<Ticket?>(null);

        // Імітує відсутність заявки для призначення.
        public Task<Ticket?> GetForAssignmentAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Ticket?>(null);

        // Викликає задану тестом функцію пошуку або повертає порожню вибірку.
        public Task<IReadOnlyList<Ticket>> SearchAsync(
            TicketSearchRequest search,
            CancellationToken cancellationToken = default) =>
            searchAsync?.Invoke(search) ?? Task.FromResult<IReadOnlyList<Ticket>>([]);

        // Викидає виняток, якщо тест несподівано запитує статистику.
        public Task<IReadOnlyList<CategoryStatisticsResponse>> GetCategoryStatisticsAsync(
            CancellationToken cancellationToken = default) => throw new NotImplementedException();

        public Task<IReadOnlyList<StatusStatisticsResponse>> GetStatusStatisticsAsync(
            CancellationToken cancellationToken = default) => throw new NotImplementedException();

        // Передає час заданій тестом функції або повертає порожній список.
        public Task<IReadOnlyList<Ticket>> GetOverdueAsync(
            DateTimeOffset now,
            CancellationToken cancellationToken = default) =>
            getOverdueAsync?.Invoke(now) ?? Task.FromResult<IReadOnlyList<Ticket>>([]);

        // Імітує відсутність користувача.
        public Task<User?> GetUserByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult<User?>(null);

        // Імітує додавання коментаря без запису в базу.
        public Task AddCommentAsync(TicketComment comment, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        // Повертає порожній список коментарів.
        public Task<IReadOnlyList<TicketComment>> GetCommentsByTicketIdAsync(
            Guid ticketId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TicketComment>>([]);

        // Імітує збереження змін без доступу до бази.
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    // Повертає заданий результат призначення для перевірки HTTP-коду.
    private sealed class StubTicketAssignmentService(
        Func<Guid, Task<TicketAssignmentResult>> assignAsync) : ITicketAssignmentService
    {
        // Передає ID заявки у функцію, задану тестом.
        public Task<TicketAssignmentResult> AssignAsync(
            Guid ticketId,
            AssignTicketRequest request,
            CancellationToken cancellationToken = default) => assignAsync(ticketId);
    }

    private sealed class StubTicketPriorityService(
        Func<Guid, ChangeTicketPriorityRequest, Task<TicketPriorityResult>> changePriorityAsync)
        : ITicketPriorityService
    {
        public Task<TicketPriorityResult> ChangePriorityAsync(
            Guid ticketId,
            ChangeTicketPriorityRequest request,
            CancellationToken cancellationToken = default) => changePriorityAsync(ticketId, request);
    }

    // Повертає заданий результат переходу для перевірки HTTP-коду.
    private sealed class StubTicketStatusService(
        Func<Guid, ChangeTicketStatusRequest, Task<TicketStatusResult>> changeStatusAsync) : ITicketStatusService
    {
        // Передає ID заявки й бажаний статус у функцію, задану тестом.
        public Task<TicketStatusResult> ChangeStatusAsync(
            Guid ticketId,
            ChangeTicketStatusRequest request,
            CancellationToken cancellationToken = default) => changeStatusAsync(ticketId, request);
    }

    // Повертає заданий результат додавання коментаря.
    private sealed class StubTicketCommentService(
        Func<Guid, CreateCommentRequest, Task<TicketCommentResult>> createAsync) : ITicketCommentService
    {
        // Передає ID заявки й запит на коментар у функцію, задану тестом.
        public Task<TicketCommentResult> CreateAsync(
            Guid ticketId,
            CreateCommentRequest request,
            CancellationToken cancellationToken = default) => createAsync(ticketId, request);
    }

    // Повертає заданий результат оновлення терміну або передає змодельований виняток.
    private sealed class StubTicketDeadlineService(
        Func<Guid, UpdateDeadlineRequest, Task<TicketDeadlineResult>> updateAsync) : ITicketDeadlineService
    {
        // Передає ID заявки й новий термін у функцію, задану тестом.
        public Task<TicketDeadlineResult> UpdateAsync(
            Guid ticketId,
            UpdateDeadlineRequest request,
            CancellationToken cancellationToken = default) => updateAsync(ticketId, request);
    }
}
