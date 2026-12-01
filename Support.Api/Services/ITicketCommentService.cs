using Support.Api.DTOs;

namespace Support.Api.Services;

// Контракт сервісу додавання коментарів до заявок.
public interface ITicketCommentService
{
    // Зберігає коментар поточного користувача або повертає причину відмови.
    Task<TicketCommentResult> CreateAsync(
        Guid ticketId,
        CreateCommentRequest request,
        CancellationToken cancellationToken = default);
}
