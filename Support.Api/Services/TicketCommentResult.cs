using Support.Api.DTOs;

namespace Support.Api.Services;

// Можливі результати спроби додати коментар.
public enum TicketCommentError
{
    None,
    InvalidText,
    TicketNotFound,
    AuthorNotFound,
    TicketClosed
}

// Містить створений коментар або причину, з якої його не збережено.
public sealed record TicketCommentResult(
    TicketCommentResponse? Comment,
    TicketCommentError Error)
{
    public bool IsSuccessful => Error == TicketCommentError.None;
}
