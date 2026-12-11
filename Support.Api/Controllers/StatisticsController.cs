using Microsoft.AspNetCore.Mvc;
using Support.Api.Data;
using Support.Api.DTOs;

namespace Support.Api.Controllers;

// HTTP-маршрути для зведеної статистики заявок.
[ApiController]
[Route("api/statistics")]
public sealed class StatisticsController(ITicketRepository ticketRepository) : ControllerBase
{
    /// <summary>Повертає кількість заявок для кожної наявної категорії.</summary>
    /// <remarks>
    /// Кількість охоплює статуси New, InProgress, Resolved і Closed. Категорії без заявок
    /// повертаються з TicketCount = 0. Підрахунок не залежить від фільтрів GET /api/tickets.
    /// </remarks>
    /// <param name="cancellationToken">Токен скасування запиту.</param>
    /// <response code="200">Масив категорій з їхніми ID, назвами та кількістю заявок.</response>
    [HttpGet("categories")]
    [ProducesResponseType(typeof(IReadOnlyList<CategoryStatisticsResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryStatisticsResponse>>> GetCategories(
        CancellationToken cancellationToken)
    {
        // Репозиторій підраховує заявки за категоріями. Ok передає отриманий список клієнту з кодом 200.
        var statistics = await ticketRepository.GetCategoryStatisticsAsync(cancellationToken);
        return Ok(statistics);
    }

    /// <summary>Повертає кількість збережених заявок для кожного визначеного статусу.</summary>
    /// <remarks>
    /// Статуси впорядковані за числовим кодом. Статуси без заявок повертаються з TicketCount = 0;
    /// підрахунок охоплює всі заявки та не залежить від фільтрів списку.
    /// </remarks>
    /// <param name="cancellationToken">Токен скасування запиту.</param>
    /// <response code="200">Масив статусів з їхніми кодами, назвами та кількістю заявок.</response>
    [HttpGet("statuses")]
    [ProducesResponseType(typeof(IReadOnlyList<StatusStatisticsResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StatusStatisticsResponse>>> GetStatuses(
        CancellationToken cancellationToken)
    {
        var statistics = await ticketRepository.GetStatusStatisticsAsync(cancellationToken);
        return Ok(statistics);
    }
}
