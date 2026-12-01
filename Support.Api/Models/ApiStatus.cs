namespace Support.Api.Models;

// Результат перевірки стану застосунку з часом у UTC.
public sealed record ApiStatus(string Name, string Environment, DateTimeOffset CheckedAtUtc);
