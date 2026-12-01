namespace Support.Api.DTOs;

// Тіло запиту з ID працівника, якого призначають відповідальним.
public sealed record AssignTicketRequest(int AssigneeId);
