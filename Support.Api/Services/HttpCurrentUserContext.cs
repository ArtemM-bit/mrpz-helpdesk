using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace Support.Api.Services;

// Визначає ідентифікатор користувача за даними поточного HTTP-запиту.
public sealed class HttpCurrentUserContext(
    IHttpContextAccessor httpContextAccessor,
    IHostEnvironment environment) : ICurrentUserContext
{
    // Тестовий заголовок для локальних запитів у середовищі Development.
    public const string DevelopmentUserIdHeader = "X-User-Id";

    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;

    public string? UserId
    {
        get
        {
            // Автентифікований запит використовує ідентифікатор із claim навіть за наявності заголовка.
            if (IsAuthenticated)
            {
                return User?.FindFirstValue(ClaimTypes.NameIdentifier);
            }

            // Для анонімного запиту в Development приймаємо рівно одне значення заголовка.
            if (environment.IsDevelopment()
                && httpContextAccessor.HttpContext?.Request.Headers.TryGetValue(
                    DevelopmentUserIdHeader, out var values) == true
                && values.Count == 1)
            {
                return values[0];
            }

            return null;
        }
    }
}
