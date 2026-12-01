using Support.Api.DTOs;

namespace Support.Api.Services;

// Контракт сервісу створення заявок.
public interface ITicketCreationService
{
    // Перевіряє запит і повертає створену заявку або помилки за полями.
    Task<CreateTicketResult> CreateAsync(
        CreateTicketRequest request,
        CancellationToken cancellationToken = default);
}
