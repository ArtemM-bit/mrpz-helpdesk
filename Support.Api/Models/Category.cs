namespace Support.Api.Models;

// Категорія об’єднує заявки одного типу.
public sealed class Category
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    // Зворотна навігація EF Core від категорії до її заявок.
    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
}
