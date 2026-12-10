namespace Support.Api.DTOs;

/// <summary>Категорія заявки для фільтрації та створення заявок.</summary>
/// <param name="Id">Цілий ID категорії.</param>
/// <param name="Name">Назва категорії.</param>
public sealed record CategoryResponse(
    int Id,
    string Name);
