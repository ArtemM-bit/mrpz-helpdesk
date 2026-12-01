using Support.Api.Models;

namespace Support.Api.DTOs;

// Тіло запиту з бажаним наступним статусом заявки.
public sealed record ChangeTicketStatusRequest(Status Status);
