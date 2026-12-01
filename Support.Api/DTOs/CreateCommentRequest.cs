namespace Support.Api.DTOs;

// Клієнт передає текст коментаря. Автора й час створення визначає сервер.
public sealed record CreateCommentRequest(string Text);
