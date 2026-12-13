using Support.Api.DTOs;

namespace Support.Api.Services;

// Контракт сервісу зміни пріоритету заявки.
public interface ITicketPriorityService
{
    // Застосовує пріоритет або повертає причину відмови.
    Task<TicketPriorityResult> ChangePriorityAsync(
        Guid ticketId,
        ChangeTicketPriorityRequest request,
        CancellationToken cancellationToken = default);
}
