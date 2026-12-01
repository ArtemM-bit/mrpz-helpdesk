using Support.Api.DTOs;
using Support.Api.Models;

namespace Support.Api.Services;

// Контракт сервісу зміни статусу заявки.
public interface ITicketStatusService
{
    // Застосовує дозволений перехід або повертає причину відмови.
    Task<TicketStatusResult> ChangeStatusAsync(
        Guid ticketId,
        ChangeTicketStatusRequest request,
        CancellationToken cancellationToken = default);
}
