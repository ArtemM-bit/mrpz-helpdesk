using Support.Api.DTOs;

namespace Support.Api.Services;

// Коди успіху та відмови під час зміни статусу.
public enum TicketStatusError
{
    None,
    InvalidStatus,
    TicketNotFound,
    InvalidTransition,
    AssigneeRequired
}

// Повертає оновлену заявку або конкретне порушення правил переходу.
public sealed record TicketStatusResult(
    TicketResponse? Ticket,
    TicketStatusError Error)
{
    public bool IsSuccessful => Error == TicketStatusError.None;
}
