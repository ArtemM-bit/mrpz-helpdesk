using Microsoft.EntityFrameworkCore;
using Support.Api.DTOs;
using Support.Api.Models;

namespace Support.Api.Data;

// Реалізує доступ до даних заявок через EF Core.
public sealed class TicketRepository(SupportDbContext dbContext) : ITicketRepository
{
    // Додає нову заявку та одразу записує її в базу.
    public async Task AddAsync(Ticket ticket, CancellationToken cancellationToken = default)
    {
        // AddAsync позначає заявку як нову в контексті. SQL INSERT виконується під час SaveChangesAsync.
        await dbContext.Tickets.AddAsync(ticket, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    // Читає заявку без відстеження змін, оскільки її використовують для відповіді API.
    public Task<Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Tickets
            .AsNoTracking()
            .SingleOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);
    }

    // Повертає відстежувану заявку, щоб подальше SaveChangesAsync записало її зміни.
    public Task<Ticket?> GetForAssignmentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Tickets
            .SingleOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);
    }

    // Формує запит до БД із необов’язковими фільтрами та переданим напрямком сортування.
    public async Task<IReadOnlyList<Ticket>> SearchAsync(
        TicketSearchRequest search,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Ticket> query = dbContext.Tickets.AsNoTracking();

        // Кожен заданий фільтр звужує попередню вибірку. Умови поєднуються через AND.
        if (search.Status.HasValue)
        {
            query = query.Where(ticket => ticket.Status == search.Status.Value);
        }

        if (search.Priority.HasValue)
        {
            query = query.Where(ticket => ticket.Priority == search.Priority.Value);
        }

        if (search.CategoryId.HasValue)
        {
            query = query.Where(ticket => ticket.CategoryId == search.CategoryId.Value);
        }

        if (search.AssigneeId.HasValue)
        {
            query = query.Where(ticket => ticket.AssigneeId == search.AssigneeId.Value);
        }

        if (search.OnlyUnassigned)
        {
            query = query.Where(ticket => ticket.AssigneeId == null);
        }

        // Текстовий фільтр шукає підрядок у заголовку або описі без урахування регістру.
        var searchText = search.Search?.Trim();
        if (!string.IsNullOrEmpty(searchText))
        {
            var normalizedSearchText = searchText.ToLower();
            query = query.Where(ticket =>
                ticket.Title.ToLower().Contains(normalizedSearchText)
                || ticket.Description.ToLower().Contains(normalizedSearchText));
        }

        // ID забезпечує сталий порядок для заявок з однаковим часом створення.
        var sortDirection = search.SortDirection?.Trim();
        query = string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase)
            ? query.OrderBy(ticket => ticket.CreatedAt).ThenBy(ticket => ticket.Id)
            : query.OrderByDescending(ticket => ticket.CreatedAt).ThenBy(ticket => ticket.Id);

        if (search.Limit is int limit)
        {
            query = query.Take(limit);
        }

        // Попередні Where, OrderBy та Take будують запит. ToListAsync виконує його в БД і повертає список.
        return await query.ToListAsync(cancellationToken);
    }

    // Читає всі категорії без відстеження змін і сортує їх за назвою за зростанням.
    public async Task<IReadOnlyList<CategoryResponse>> GetCategoriesAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Categories
            .AsNoTracking()
            .OrderBy(category => category.Name)
            .ThenBy(category => category.Id)
            .Select(category => new CategoryResponse(category.Id, category.Name))
            .ToListAsync(cancellationToken);
    }

    // Відбирає працівників підтримки й сортує їх за повним ім'ям за зростанням.
    public async Task<IReadOnlyList<SupportUserResponse>> GetSupportEmployeesAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Users
            .AsNoTracking()
            .Where(user => user.IsSupportEmployee)
            .OrderBy(user => user.FullName)
            .ThenBy(user => user.Id)
            .Select(user => new SupportUserResponse(user.Id, user.FullName))
            .ToListAsync(cancellationToken);
    }

    // Підраховує заявки за категоріями, а потім додає нуль для категорій без заявок.
    public async Task<IReadOnlyList<CategoryStatisticsResponse>> GetCategoryStatisticsAsync(
        CancellationToken cancellationToken = default)
    {
        var ticketCounts = await dbContext.Tickets
            .AsNoTracking()
            .GroupBy(ticket => ticket.CategoryId)
            .Select(group => new { CategoryId = group.Key, TicketCount = group.Count() })
            .ToDictionaryAsync(group => group.CategoryId, group => group.TicketCount, cancellationToken);

        var categories = await dbContext.Categories
            .AsNoTracking()
            .OrderBy(category => category.Id)
            .Select(category => new { category.Id, category.Name })
            .ToListAsync(cancellationToken);

        return categories
            .Select(category => new CategoryStatisticsResponse(
                category.Id,
                category.Name,
                ticketCounts.GetValueOrDefault(category.Id)))
            .ToList();
    }

    // Підраховує всі заявки за статусами та включає визначені статуси без заявок із нульовим лічильником.
    public async Task<IReadOnlyList<StatusStatisticsResponse>> GetStatusStatisticsAsync(
        CancellationToken cancellationToken = default)
    {
        var ticketCounts = await dbContext.Tickets
            .AsNoTracking()
            .GroupBy(ticket => ticket.Status)
            .Select(group => new { Status = group.Key, TicketCount = group.Count() })
            .ToDictionaryAsync(group => group.Status, group => group.TicketCount, cancellationToken);

        return Enum.GetValues<Status>()
            .OrderBy(status => (int)status)
            .Select(status => new StatusStatisticsResponse(
                status,
                status.ToString(),
                ticketCounts.GetValueOrDefault(status)))
            .ToList();
    }

    // Відбирає прострочені активні заявки й сортує за терміном виконання, а для однакових термінів — за ID.
    public async Task<IReadOnlyList<Ticket>> GetOverdueAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var utcNow = now.ToUniversalTime();
        return await dbContext.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.DueAt.HasValue
                && ticket.DueAt.Value < utcNow
                && (ticket.Status == Status.New || ticket.Status == Status.InProgress))
            .OrderBy(ticket => ticket.DueAt)
            .ThenBy(ticket => ticket.Id)
            .ToListAsync(cancellationToken);
    }

    // Повертає користувача із заданим ID або null за відсутності.
    public Task<User?> GetUserByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return dbContext.Users.SingleOrDefaultAsync(user => user.Id == id, cancellationToken);
    }

    // Додає коментар і одразу зберігає його в базі.
    public async Task AddCommentAsync(TicketComment comment, CancellationToken cancellationToken = default)
    {
        await dbContext.TicketComments.AddAsync(comment, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    // Читає коментарі від найстарішого до найновішого, з додатковим сортуванням за ID.
    public async Task<IReadOnlyList<TicketComment>> GetCommentsByTicketIdAsync(
        Guid ticketId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.TicketComments
            .AsNoTracking()
            .Where(comment => comment.TicketId == ticketId)
            .OrderBy(comment => comment.CreatedAt)
            .ThenBy(comment => comment.Id)
            .ToListAsync(cancellationToken);
    }

    // Записує зміни сутностей, які відстежує поточний контекст.
    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
