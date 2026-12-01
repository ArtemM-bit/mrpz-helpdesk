using Support.Api.Models;

namespace Support.Api.Services;

// Контракт для службової перевірки стану API.
public interface IStatusService
{
    // Повертає назву сервісу, середовище та час перевірки.
    ApiStatus GetStatus();
}
