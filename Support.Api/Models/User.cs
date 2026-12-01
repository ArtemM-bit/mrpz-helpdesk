namespace Support.Api.Models;

// Користувач системи може залишати коментарі та, за наявності відповідної ролі, опрацьовувати заявки.
public sealed class User
{
    public int Id { get; set; }

    public string FullName { get; set; } = string.Empty;

    // Ознака працівника підтримки, якого можна призначити відповідальним.
    public bool IsSupportEmployee { get; set; }

    public ICollection<Ticket> AssignedTickets { get; set; } = [];

    public ICollection<TicketComment> Comments { get; set; } = [];
}
