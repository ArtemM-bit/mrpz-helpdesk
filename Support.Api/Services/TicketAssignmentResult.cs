using Support.Api.DTOs;

namespace Support.Api.Services;

// Результати призначення, які контролер перетворює на HTTP-коди.
public enum TicketAssignmentError
{
    None,
    TicketNotFound,
    InvalidAssignee,
    TicketClosed
}

// Містить оновлену заявку в разі успіху або конкретну причину відмови.
public sealed record TicketAssignmentResult(
    TicketResponse? Ticket,
    TicketAssignmentError Error)
{
    public bool IsSuccessful => Error == TicketAssignmentError.None;
}
