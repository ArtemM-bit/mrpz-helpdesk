namespace Support.Api.Models;

// Доменне правило для обчислення ознаки прострочення заявки.
public static class TicketOverdueRules
{
    // Лише активна заявка з установленим терміном, строго меншим за поточний час, вважається простроченою.
    public static bool IsOverdue(Ticket ticket, DateTimeOffset now)
    {
        return ticket.DueAt.HasValue
            && ticket.DueAt.Value.ToUniversalTime() < now.ToUniversalTime()
            && ticket.Status is Status.New or Status.InProgress;
    }
}
