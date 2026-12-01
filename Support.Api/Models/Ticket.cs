namespace Support.Api.Models;

// Збережена заявка з категорією, пріоритетом, статусом та історією коментарів.
public sealed class Ticket
{
    public Guid Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int CategoryId { get; set; }

    public Priority Priority { get; set; }

    public Status Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    // Нова заявка може залишатися без відповідального.
    public int? AssigneeId { get; set; }

    // Час переходу в Resolved, який зберігається після закриття заявки.
    public DateTimeOffset? ResolvedAt { get; set; }

    // Необов’язковий термін виконання. Ознака прострочення обчислюється під час читання.
    public DateTimeOffset? DueAt { get; set; }

    // Навігаційні властивості EF Core для пов’язаних категорії, працівника й коментарів.
    public Category Category { get; set; } = null!;

    public User? Assignee { get; set; }

    public ICollection<TicketComment> Comments { get; set; } = [];
}
