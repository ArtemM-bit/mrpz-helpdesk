namespace Support.Api.DTOs;

/// <summary>Працівник підтримки, якого можна призначити відповідальним за заявку.</summary>
/// <param name="Id">Цілий ID працівника підтримки.</param>
/// <param name="FullName">Повне ім'я працівника підтримки.</param>
public sealed record SupportUserResponse(
    int Id,
    string FullName);
