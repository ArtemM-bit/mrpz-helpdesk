using Support.Api.Models;

namespace Support.Api.Services;

// Формує відомості для маршруту перевірки стану API.
public sealed class StatusService(IHostEnvironment environment, IClock clock) : IStatusService
{
    // Читає назву середовища з хоста, а час бере з підключеного годинника.
    public ApiStatus GetStatus() => new("Support.Api", environment.EnvironmentName, clock.UtcNow);
}
