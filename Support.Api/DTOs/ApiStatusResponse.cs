namespace Support.Api.DTOs;

// Тіло HTTP-відповіді маршруту перевірки стану API.
public sealed record ApiStatusResponse(string Name, string Environment, DateTimeOffset CheckedAtUtc);
