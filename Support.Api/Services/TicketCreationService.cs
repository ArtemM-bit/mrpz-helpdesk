using Support.Api.Data;
using Support.Api.DTOs;

namespace Support.Api.Services;

// Поєднує перевірку даних і збереження нової заявки.
public sealed class TicketCreationService(
    ITicketRepository ticketRepository,
    CreateTicketRequestValidator validator,
    IClock clock) : ITicketCreationService
{
    // Зберігає заявку з нормалізованого запиту після успішної валідації.
    public async Task<CreateTicketResult> CreateAsync(
        CreateTicketRequest request,
        CancellationToken cancellationToken = default)
    {
        // Валідатор повертає очищені дані або словник помилок. При помилках репозиторій ще не викликаємо.
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return new CreateTicketResult(null, validation.Errors);
        }

        // Час створення задає сервіс. Мапер додає UUID і початковий статус.
        var ticket = validation.NormalizedRequest!.ToTicket(clock.UtcNow.ToUniversalTime());
        // AddAsync у репозиторії викликає SaveChangesAsync. Лише після запису формуємо успішний результат.
        await ticketRepository.AddAsync(ticket, cancellationToken);

        // ToResponse створює DTO заявки для клієнта. Порожній словник означає, що помилок валідації немає.
        return new CreateTicketResult(ticket.ToResponse(), new Dictionary<string, string[]>());
    }
}
