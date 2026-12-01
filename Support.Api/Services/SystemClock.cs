namespace Support.Api.Services;

// Реалізація IClock, що використовує системний годинник UTC.
public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
