using System.ComponentModel.DataAnnotations;
using Support.Api.Models;

namespace Support.Api.DTOs;

// Поля, які клієнт передає під час створення заявки.
public sealed record CreateTicketRequest
{
    // Заголовок, за яким заявку видно у списку.
    [Required]
    [MaxLength(150)]
    public required string Title { get; init; }

    // Детальний опис проблеми або запиту користувача.
    [Required]
    [MaxLength(4000)]
    public required string Description { get; init; }

    // ID наявної категорії. Сервіс перевіряє його в базі даних.
    [Required]
    public int CategoryId { get; init; }

    // Якщо пріоритет не переданий, використовується нульове значення Low.
    public Priority Priority { get; init; }
}
