using Microsoft.EntityFrameworkCore;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;

namespace Support.UnitTests;

// Перевіряє збереження, пошук, прострочення та статистику репозиторію EF Core.
public sealed class TicketRepositoryTests
{
    // Простроченими є лише активні заявки з минулим терміном. Порядок визначають термін і ID.
    [Fact]
    public async Task GetOverdueAsync_FiltersAndOrdersActiveOverdueTickets()
    {
        var databaseName = Guid.NewGuid().ToString();
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;
        var now = new DateTimeOffset(2026, 11, 21, 12, 0, 0, TimeSpan.Zero);
        var firstId = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var secondId = Guid.Parse("00000000-0000-0000-0000-000000000001");

        await using (var context = new SupportDbContext(options))
        {
            await context.Database.EnsureCreatedAsync();
            context.Tickets.AddRange(
                CreateTicket(firstId, Status.New, now.AddHours(-1)),
                CreateTicket(secondId, Status.InProgress, now.AddHours(-1)),
                CreateTicket(Guid.NewGuid(), Status.Resolved, now.AddHours(-2)),
                CreateTicket(Guid.NewGuid(), Status.Closed, now.AddHours(-3)),
                CreateTicket(Guid.NewGuid(), Status.New, null),
                CreateTicket(Guid.NewGuid(), Status.New, now));
            await context.SaveChangesAsync();
        }

        await using var readContext = new SupportDbContext(options);
        var tickets = await new TicketRepository(readContext).GetOverdueAsync(now);

        Assert.Equal([secondId, firstId], tickets.Select(ticket => ticket.Id).ToArray());
        Assert.All(tickets, ticket =>
        {
            Assert.True(ticket.DueAt.HasValue);
            Assert.True(ticket.DueAt.Value < now);
            Assert.True(ticket.Status is Status.New or Status.InProgress);
        });
    }

    // За відсутності прострочених заявок репозиторій повертає порожній список.
    [Fact]
    public async Task GetOverdueAsync_NoMatches_ReturnsEmptyList()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new SupportDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var tickets = await new TicketRepository(context).GetOverdueAsync(DateTimeOffset.UtcNow);

        Assert.Empty(tickets);
    }

    // Повторне читання з нового контексту підтверджує, що додавання записує заявку.
    [Fact]
    public async Task AddAsync_TicketCanBeReadFromANewContext()
    {
        var databaseName = Guid.NewGuid().ToString();
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;
        var ticket = new Ticket
        {
            Id = Guid.NewGuid(),
            Title = "Заявка",
            Description = "Опис заявки",
            CategoryId = 1,
            Priority = Priority.High,
            Status = Status.New,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await using (var writeContext = new SupportDbContext(options))
        {
            await writeContext.Database.EnsureCreatedAsync();
            await new TicketRepository(writeContext).AddAsync(ticket);
        }

        await using var readContext = new SupportDbContext(options);
        var savedTicket = await new TicketRepository(readContext).GetByIdAsync(ticket.Id);

        Assert.NotNull(savedTicket);
        Assert.Equal(ticket.Id, savedTicket.Id);
        Assert.Equal(ticket.Title, savedTicket.Title);
        Assert.Equal(ticket.Description, savedTicket.Description);
        Assert.Equal(ticket.CategoryId, savedTicket.CategoryId);
    }

    // Результати пошуку відповідають фільтрам і мають сталий порядок при збігу дат.
    [Fact]
    public async Task SearchAsync_FiltersAndSortsDeterministically()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var createdAt = new DateTimeOffset(2026, 1, 15, 10, 30, 0, TimeSpan.Zero);
        var sameDateTicketId = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var lowerIdTicketId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var newerTicketId = Guid.Parse("00000000-0000-0000-0000-000000000003");

        await using (var context = new SupportDbContext(options))
        {
            await context.Database.EnsureCreatedAsync();
            context.Tickets.AddRange(
                new Ticket
                {
                    Id = sameDateTicketId,
                    Title = "Друга",
                    Description = "Опис",
                    CategoryId = 1,
                    Priority = Priority.High,
                    Status = Status.New,
                    CreatedAt = createdAt
                },
                new Ticket
                {
                    Id = lowerIdTicketId,
                    Title = "Перша",
                    Description = "Опис",
                    CategoryId = 1,
                    Priority = Priority.High,
                    Status = Status.New,
                    CreatedAt = createdAt
                },
                new Ticket
                {
                    Id = newerTicketId,
                    Title = "Новіша",
                    Description = "Опис",
                    CategoryId = 1,
                    Priority = Priority.High,
                    Status = Status.New,
                    CreatedAt = createdAt.AddHours(1)
                });
            await context.SaveChangesAsync();
        }

        await using var readContext = new SupportDbContext(options);
        var tickets = await new TicketRepository(readContext).SearchAsync(
            new TicketSearchRequest(Priority: Priority.High, CategoryId: 1, Status: Status.New, SortDirection: "asc"));

        Assert.Equal(3, tickets.Count);
        Assert.Equal([lowerIdTicketId, sameDateTicketId, newerTicketId], tickets.Select(ticket => ticket.Id));

        var limited = await new TicketRepository(readContext).SearchAsync(
            new TicketSearchRequest(
                Priority: Priority.High,
                CategoryId: 1,
                Status: Status.New,
                SortDirection: "asc",
                Limit: 2));
        Assert.Equal([lowerIdTicketId, sameDateTicketId], limited.Select(ticket => ticket.Id));

        var descending = await new TicketRepository(readContext).SearchAsync(
            new TicketSearchRequest(Priority: Priority.High, CategoryId: 1, Status: Status.New, SortDirection: "desc"));

        Assert.Equal(
            createdAt.AddHours(1),
            descending.First().CreatedAt);
        Assert.Equal(newerTicketId, descending.First().Id);
        Assert.Equal(lowerIdTicketId, descending.Skip(1).First().Id);
        Assert.Equal(sameDateTicketId, descending.Skip(2).First().Id);

        var noMatches = await new TicketRepository(readContext).SearchAsync(
            new TicketSearchRequest(Priority: Priority.Critical, CategoryId: 999, Status: Status.Closed, SortDirection: "asc"));

        Assert.Empty(noMatches);
    }

    // За відсутності заявок усі категорії повертаються з нульовим лічильником у порядку ID.
    [Fact]
    public async Task GetCategoryStatisticsAsync_NoTickets_ReturnsEveryCategoryWithZeroCountInIdOrder()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var context = new SupportDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var statistics = await new TicketRepository(context).GetCategoryStatisticsAsync();

        Assert.Equal([1, 2, 3, 4, 5], statistics.Select(category => category.CategoryId));
        Assert.All(statistics, category => Assert.Equal(0, category.TicketCount));
    }

    // Статистика статусів повертає всі визначені значення в числовому порядку з нульовими лічильниками.
    [Fact]
    public async Task GetStatusStatisticsAsync_NoTickets_ReturnsEveryStatusWithZeroCountInCodeOrder()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var context = new SupportDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var statistics = await new TicketRepository(context).GetStatusStatisticsAsync();

        Assert.Equal([Status.New, Status.InProgress, Status.Resolved, Status.Closed], statistics.Select(item => item.Status));
        Assert.Equal(["New", "InProgress", "Resolved", "Closed"], statistics.Select(item => item.StatusName));
        Assert.All(statistics, item => Assert.Equal(0, item.TicketCount));
    }

    // Підрахунок охоплює всі збережені заявки, а незаповнений статус має нульовий лічильник.
    [Fact]
    public async Task GetStatusStatisticsAsync_CountsTicketsAndIncludesEmptyStatuses()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var context = new SupportDbContext(options);
        await context.Database.EnsureCreatedAsync();
        context.Tickets.AddRange(
            CreateTicket(Status.New, 1),
            CreateTicket(Status.New, 2),
            CreateTicket(Status.InProgress, 1),
            CreateTicket(Status.Closed, 3));
        await context.SaveChangesAsync();

        var statistics = await new TicketRepository(context).GetStatusStatisticsAsync();

        Assert.Equal([2, 1, 0, 1], statistics.Select(item => item.TicketCount));
        Assert.Equal(4, statistics.Sum(item => item.TicketCount));
    }

    // Підрахунок у кожній категорії враховує всі статуси.
    [Fact]
    public async Task GetCategoryStatisticsAsync_CountsEveryStatusPerCategory()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var context = new SupportDbContext(options);
        await context.Database.EnsureCreatedAsync();
        context.Tickets.AddRange(
            CreateTicket(Status.New, 1),
            CreateTicket(Status.InProgress, 1),
            CreateTicket(Status.Resolved, 3),
            CreateTicket((Status)99, 3));
        await context.SaveChangesAsync();

        var repository = new TicketRepository(context);
        var statisticsBeforeCreate = await repository.GetCategoryStatisticsAsync();
        Assert.Equal(4, statisticsBeforeCreate.Sum(category => category.TicketCount));
        Assert.Equal(2, statisticsBeforeCreate.Single(category => category.CategoryId == 3).TicketCount);

        await repository.AddAsync(CreateTicket(Status.Closed, 3));
        var statistics = await repository.GetCategoryStatisticsAsync();

        Assert.Equal(5, statistics.Sum(category => category.TicketCount));
        Assert.Equal(2, statistics.Single(category => category.CategoryId == 1).TicketCount);
        Assert.Equal(3, statistics.Single(category => category.CategoryId == 3).TicketCount);
        Assert.All(
            statistics.Where(category => category.CategoryId is 2 or 4 or 5),
            category => Assert.Equal(0, category.TicketCount));
        Assert.Equal(5, await context.Tickets.CountAsync());
    }

    // Готує заявку із заданими статусом і категорією для статистики.
    private static Ticket CreateTicket(Status status, int categoryId) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Заявка",
        Description = "Опис заявки",
        CategoryId = categoryId,
        Priority = Priority.Medium,
        Status = status,
        CreatedAt = DateTimeOffset.UtcNow
    };

    // Готує заявку з явними ID і терміном для перевірки прострочення та сортування.
    private static Ticket CreateTicket(Guid id, Status status, DateTimeOffset? dueAt) => new()
    {
        Id = id,
        Title = "Заявка",
        Description = "Опис заявки",
        CategoryId = 1,
        Priority = Priority.Medium,
        Status = status,
        CreatedAt = DateTimeOffset.UtcNow,
        DueAt = dueAt
    };
}
