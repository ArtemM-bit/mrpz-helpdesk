using System.Globalization;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;

namespace Support.Api.Services;

// Застосовує правила створення коментаря та визначає автора на сервері.
public sealed class TicketCommentService(
    ITicketRepository ticketRepository,
    ICurrentUserContext currentUserContext,
    IClock clock) : ITicketCommentService
{
    // Перевіряє текст, заявку та користувача перед збереженням коментаря.
    public async Task<TicketCommentResult> CreateAsync(
        Guid ticketId,
        CreateCommentRequest request,
        CancellationToken cancellationToken = default)
    {
        var text = request.Text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 2000)
        {
            return new TicketCommentResult(null, TicketCommentError.InvalidText);
        }

        // Потрібна наявна заявка, щоб прив’язати до неї коментар і перевірити її статус.
        var ticket = await ticketRepository.GetForAssignmentAsync(ticketId, cancellationToken);
        if (ticket is null)
        {
            return new TicketCommentResult(null, TicketCommentError.TicketNotFound);
        }

        // Ідентифікатор з контексту має бути числом у форматі без знаків і пробілів.
        if (!int.TryParse(currentUserContext.UserId, NumberStyles.None, CultureInfo.InvariantCulture, out var authorId))
        {
            return new TicketCommentResult(null, TicketCommentError.AuthorNotFound);
        }

        // Коректний формат ID ще не гарантує існування користувача. Перевіряємо запис у БД.
        var author = await ticketRepository.GetUserByIdAsync(authorId, cancellationToken);
        if (author is null)
        {
            return new TicketCommentResult(null, TicketCommentError.AuthorNotFound);
        }

        if (ticket.Status == Status.Closed)
        {
            return new TicketCommentResult(null, TicketCommentError.TicketClosed);
        }

        // UUID і час генерує сервер після проходження всіх перевірок.
        var comment = new TicketComment
        {
            Id = Guid.NewGuid(),
            TicketId = ticket.Id,
            AuthorId = author.Id,
            Text = text,
            CreatedAt = clock.UtcNow,
            Author = author
        };

        // Репозиторій записує коментар у БД. Після цього повертаємо DTO з його ID, автором і часом.
        await ticketRepository.AddCommentAsync(comment, cancellationToken);

        return new TicketCommentResult(
            new TicketCommentResponse(comment.Id, comment.Text, comment.AuthorId, comment.CreatedAt),
            TicketCommentError.None);
    }
}
