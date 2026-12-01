namespace Support.Api.Services;

// Джерело часу UTC, яке тести можуть підмінити фіксованим значенням.
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
