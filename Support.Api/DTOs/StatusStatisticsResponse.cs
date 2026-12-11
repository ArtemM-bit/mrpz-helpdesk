using Support.Api.Models;

namespace Support.Api.DTOs;

/// <summary>Кількість збережених заявок для визначеного статусу.</summary>
/// <param name="Status">Числовий код статусу.</param>
/// <param name="StatusName">Назва статусу.</param>
/// <param name="TicketCount">Кількість заявок зі статусом; для порожнього статусу дорівнює нулю.</param>
public sealed record StatusStatisticsResponse(
    Status Status,
    string StatusName,
    int TicketCount);
