using Support.Api.DTOs;

namespace Support.Api.Services;

// Коди успіху та відмови під час зміни пріоритету.
public enum TicketPriorityError
{
    None,
    InvalidPriority,
    TicketNotFound,
    TicketClosed
}

// Повертає оновлену заявку або конкретну причину відмови.
public sealed record TicketPriorityResult(
    TicketResponse? Ticket,
    TicketPriorityError Error)
{
    public bool IsSuccessful => Error == TicketPriorityError.None;
}
