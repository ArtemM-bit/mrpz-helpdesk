using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;

namespace Support.Api.Services;

// Керує переходами між етапами опрацювання заявки.
public sealed class TicketStatusService(ITicketRepository ticketRepository, IClock clock) : ITicketStatusService
{
    // Перевіряє бажаний статус, допустимість переходу та призначення відповідального.
    public async Task<TicketStatusResult> ChangeStatusAsync(
        Guid ticketId,
        ChangeTicketStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(request.Status))
        {
            return new TicketStatusResult(null, TicketStatusError.InvalidStatus);
        }

        // Завантажуємо відстежувану заявку, щоб перевірити її поточний статус і зберегти зміни.
        var ticket = await ticketRepository.GetForAssignmentAsync(ticketId, cancellationToken);
        if (ticket is null)
        {
            return new TicketStatusResult(null, TicketStatusError.TicketNotFound);
        }

        // Заявка проходить етапи від New до Closed послідовно.
        var isAllowedTransition = (ticket.Status, request.Status) is
            (Status.New, Status.InProgress) or
            (Status.InProgress, Status.Resolved) or
            (Status.Resolved, Status.Closed);

        if (!isAllowedTransition)
        {
            return new TicketStatusResult(null, TicketStatusError.InvalidTransition);
        }

        if (ticket.Status == Status.New && ticket.AssigneeId is null)
        {
            return new TicketStatusResult(null, TicketStatusError.AssigneeRequired);
        }

        ticket.Status = request.Status;
        // Час вирішення фіксуємо під час переходу в Resolved і зберігаємо під час закриття.
        if (request.Status == Status.Resolved)
        {
            ticket.ResolvedAt = clock.UtcNow;
        }

        // EF Core записує новий статус. Під час переходу в Resolved він також записує час вирішення.
        await ticketRepository.SaveChangesAsync(cancellationToken);

        return new TicketStatusResult(ticket.ToResponse(), TicketStatusError.None);
    }
}
