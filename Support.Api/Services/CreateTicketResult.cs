using Support.Api.DTOs;

namespace Support.Api.Services;

// Результат містить збережену заявку або помилки валідації за полями.
public sealed record CreateTicketResult(
    TicketResponse? Ticket,
    IReadOnlyDictionary<string, string[]> Errors)
{
    public bool IsValid => Errors.Count == 0;
}
