using Support.Api.DTOs;

namespace Support.Api.Services;

// Контракт сервісу встановлення термінів виконання.
public interface ITicketDeadlineService
{
    // Установлює або замінює термін, коли статус заявки та нова дата це дозволяють.
    Task<TicketDeadlineResult> UpdateAsync(
        Guid ticketId,
        UpdateDeadlineRequest request,
        CancellationToken cancellationToken = default);
}
