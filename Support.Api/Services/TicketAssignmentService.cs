using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;

namespace Support.Api.Services;

// Застосовує правила призначення відповідального працівника.
public sealed class TicketAssignmentService(ITicketRepository ticketRepository) : ITicketAssignmentService
{
    // Перевіряє заявку та працівника перед зміною відповідального.
    public async Task<TicketAssignmentResult> AssignAsync(
        Guid ticketId,
        AssignTicketRequest request,
        CancellationToken cancellationToken = default)
    {
        // EF Core відстежує отриману заявку, тому зміна AssigneeId буде записана під час SaveChangesAsync.
        var ticket = await ticketRepository.GetForAssignmentAsync(ticketId, cancellationToken);
        if (ticket is null)
        {
            return new TicketAssignmentResult(null, TicketAssignmentError.TicketNotFound);
        }

        // Призначення дозволене лише користувачам з ознакою працівника підтримки.
        var assignee = await ticketRepository.GetUserByIdAsync(request.AssigneeId, cancellationToken);
        if (assignee is null || !assignee.IsSupportEmployee)
        {
            return new TicketAssignmentResult(null, TicketAssignmentError.InvalidAssignee);
        }

        if (ticket.Status == Status.Closed)
        {
            return new TicketAssignmentResult(null, TicketAssignmentError.TicketClosed);
        }

        // Заміна відповідального зберігає поточний статус заявки.
        ticket.AssigneeId = assignee.Id;
        // Зберігаємо зміну в БД перед тим, як повернути оновлену заявку.
        await ticketRepository.SaveChangesAsync(cancellationToken);

        return new TicketAssignmentResult(ticket.ToResponse(), TicketAssignmentError.None);
    }
}
