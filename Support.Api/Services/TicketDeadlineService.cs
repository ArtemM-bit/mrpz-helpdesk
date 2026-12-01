using System.Globalization;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;

namespace Support.Api.Services;

// Перевіряє та зберігає термін виконання активної заявки.
public sealed class TicketDeadlineService(
    ITicketRepository ticketRepository,
    IClock clock) : ITicketDeadlineService
{
    // Підтримує час із хвилинами, секундами або дробовими секундами та явним зміщенням.
    private static readonly string[] DueAtFormats =
    [
        "yyyy-MM-dd'T'HH:mmzzz",
        "yyyy-MM-dd'T'HH:mm:sszzz",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz"
    ];

    // Оновлює термін лише для активної заявки та лише на майбутній момент.
    public async Task<TicketDeadlineResult> UpdateAsync(
        Guid ticketId,
        UpdateDeadlineRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Репозиторій повертає заявку, яку EF Core може оновити, або null для невідомого ID.
        var ticket = await ticketRepository.GetForAssignmentAsync(ticketId, cancellationToken);
        if (ticket is null)
        {
            return new TicketDeadlineResult(null, TicketDeadlineError.TicketNotFound, EmptyErrors());
        }

        if (ticket.Status is Status.Resolved or Status.Closed)
        {
            return new TicketDeadlineResult(null, TicketDeadlineError.InvalidStatus, EmptyErrors());
        }

        if (!TryParseDueAt(request.DueAt, out var dueAt))
        {
            return InvalidDueAt("Дата має бути у форматі ISO 8601 з часовим зміщенням або Z.");
        }

        // Порівнюємо дату з одним UTC-моментом і повторно використовуємо його для відповіді.
        var now = clock.UtcNow.ToUniversalTime();
        dueAt = dueAt.ToUniversalTime();
        if (dueAt <= now)
        {
            return InvalidDueAt("Термін виконання має бути пізніше за поточний час.");
        }

        ticket.DueAt = dueAt;
        // Зберігаємо новий DueAt і формуємо відповідь з тим самим now, за яким перевіряли дату.
        await ticketRepository.SaveChangesAsync(cancellationToken);

        return new TicketDeadlineResult(ticket.ToResponse(now), TicketDeadlineError.None, EmptyErrors());
    }

    // Читає прийняті формати часу незалежно від регіональних налаштувань сервера.
    private static bool TryParseDueAt(string? value, out DateTimeOffset dueAt)
    {
        dueAt = default;
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        // Суфікс Z перетворюємо на нульове зміщення для спільного шаблону розбору.
        var normalizedValue = value.EndsWith('Z')
            ? value[..^1] + "+00:00"
            : value;

        return DateTimeOffset.TryParseExact(
            normalizedValue,
            DueAtFormats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out dueAt);
    }

    // Формує помилку, яку клієнт може показати біля поля DueAt.
    private static TicketDeadlineResult InvalidDueAt(string message) =>
        new(
            null,
            TicketDeadlineError.InvalidDueAt,
            new Dictionary<string, string[]>
            {
                [nameof(UpdateDeadlineRequest.DueAt)] = [message]
            });

    // Повертає порожній набір для успіху та помилок, що стосуються заявки загалом.
    private static IReadOnlyDictionary<string, string[]> EmptyErrors() =>
        new Dictionary<string, string[]>();
}
