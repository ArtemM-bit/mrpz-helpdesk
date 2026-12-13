using System.ComponentModel.DataAnnotations;

namespace Support.Api.DTOs;

/// <summary>Запит на встановлення пріоритету заявки.</summary>
public sealed record ChangeTicketPriorityRequest
{
    /// <summary>Обов’язковий числовий код: 0 — Low, 1 — Medium, 2 — High або 3 — Critical.</summary>
    [Required]
    [Range(0, 3)]
    public int? Priority { get; init; }
}
