using Support.Api.DTOs;

namespace Support.Api.Services;

// Контракт сервісу призначення відповідального.
public interface ITicketAssignmentService
{
    // Змінює відповідального або повертає причину відмови.
    Task<TicketAssignmentResult> AssignAsync(
        Guid ticketId,
        AssignTicketRequest request,
        CancellationToken cancellationToken = default);
}
