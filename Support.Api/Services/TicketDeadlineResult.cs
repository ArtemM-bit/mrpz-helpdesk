using Support.Api.DTOs;

namespace Support.Api.Services;

// Можливі результати оновлення терміну виконання.
public enum TicketDeadlineError
{
    None,
    InvalidDueAt,
    TicketNotFound,
    InvalidStatus
}

// Містить оновлену заявку, код результату й помилки поля DueAt, якщо вони є.
public sealed record TicketDeadlineResult(
    TicketResponse? Ticket,
    TicketDeadlineError Error,
    IReadOnlyDictionary<string, string[]> Errors)
{
    public bool IsSuccessful => Error == TicketDeadlineError.None;
}
