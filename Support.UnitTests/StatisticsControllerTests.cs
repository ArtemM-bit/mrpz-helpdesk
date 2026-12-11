using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Support.Api.Controllers;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;

namespace Support.UnitTests;

// Перевіряє відповідь контролера категорій разом із репозиторієм InMemory.
public sealed class StatisticsControllerTests
{
    // Контролер повертає всі категорії в порядку ID, включно з категоріями без заявок.
    [Fact]
    public async Task GetCategories_ReturnsAllCategoriesInStableOrder()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new SupportDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var controller = new StatisticsController(new TicketRepository(context));
        var result = await controller.GetCategories(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var statistics = Assert.IsAssignableFrom<IReadOnlyList<CategoryStatisticsResponse>>(ok.Value);
        Assert.Equal("api/statistics", typeof(StatisticsController).GetCustomAttribute<RouteAttribute>()?.Template);
        Assert.Equal("categories", typeof(StatisticsController).GetMethod(nameof(controller.GetCategories))
            ?.GetCustomAttribute<HttpGetAttribute>()?.Template);
        Assert.Equal([1, 2, 3, 4, 5], statistics.Select(category => category.CategoryId));
        Assert.All(statistics, category => Assert.Equal(0, category.TicketCount));
        Assert.All(statistics, category => Assert.False(string.IsNullOrWhiteSpace(category.CategoryName)));
    }

    // Контролер повертає 200 і всі чотири статуси в числовому порядку з точними лічильниками.
    [Fact]
    public async Task GetStatuses_ReturnsAllStatusesInCodeOrderWithCounts()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new SupportDbContext(options);
        await context.Database.EnsureCreatedAsync();
        context.Tickets.AddRange(
            CreateTicket(Status.New),
            CreateTicket(Status.New),
            CreateTicket(Status.InProgress),
            CreateTicket(Status.Closed));
        await context.SaveChangesAsync();

        var controller = new StatisticsController(new TicketRepository(context));
        var result = await controller.GetStatuses(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var statistics = Assert.IsAssignableFrom<IReadOnlyList<StatusStatisticsResponse>>(ok.Value);
        Assert.Equal("statuses", typeof(StatisticsController).GetMethod(nameof(controller.GetStatuses))
            ?.GetCustomAttribute<HttpGetAttribute>()?.Template);
        Assert.Equal([Status.New, Status.InProgress, Status.Resolved, Status.Closed], statistics.Select(item => item.Status));
        Assert.Equal(["New", "InProgress", "Resolved", "Closed"], statistics.Select(item => item.StatusName));
        Assert.Equal([2, 1, 0, 1], statistics.Select(item => item.TicketCount));
    }

    private static Ticket CreateTicket(Status status) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Заявка",
        Description = "Опис заявки",
        CategoryId = 1,
        Priority = Priority.Medium,
        Status = status,
        CreatedAt = DateTimeOffset.UtcNow
    };
}
