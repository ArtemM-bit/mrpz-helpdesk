namespace Support.Api.DTOs;

// Дані коментаря у відповіді API, включно із серверними ID автора та часом створення.
public sealed record TicketCommentResponse(
    Guid Id,
    string Text,
    int AuthorId,
    DateTimeOffset CreatedAt);
