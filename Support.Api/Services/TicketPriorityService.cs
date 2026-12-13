using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;

namespace Support.Api.Services;

// Змінює пріоритет відкритої заявки та зберігає його в репозиторії.
public sealed class TicketPriorityService(ITicketRepository ticketRepository) : ITicketPriorityService
{
    // Перевіряє пріоритет і статус заявки перед збереженням змін.
    public async Task<TicketPriorityResult> ChangePriorityAsync(
        Guid ticketId,
        ChangeTicketPriorityRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Priority is not int priorityValue || !Enum.IsDefined((Priority)priorityValue))
        {
            return new TicketPriorityResult(null, TicketPriorityError.InvalidPriority);
        }

        var ticket = await ticketRepository.GetForAssignmentAsync(ticketId, cancellationToken);
        if (ticket is null)
        {
            return new TicketPriorityResult(null, TicketPriorityError.TicketNotFound);
        }

        if (ticket.Status == Status.Closed)
        {
            return new TicketPriorityResult(null, TicketPriorityError.TicketClosed);
        }

        ticket.Priority = (Priority)priorityValue;
        await ticketRepository.SaveChangesAsync(cancellationToken);

        return new TicketPriorityResult(ticket.ToResponse(), TicketPriorityError.None);
    }
}
