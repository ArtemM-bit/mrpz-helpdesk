using Support.Api.Data;
using Support.Api.Models;

namespace Support.IntegrationTests;

[Collection("PostgreSQL integration tests")]
public sealed class StatusStatisticsPostgreSqlTests
{
    [Fact]
    public async Task GetStatusStatisticsAsync_ReturnsEveryStatusWithCountsAndZeroes()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync();
        database.Context.Tickets.AddRange(
            CreateTicket(Status.New),
            CreateTicket(Status.New),
            CreateTicket(Status.InProgress),
            CreateTicket(Status.Closed));
        await database.Context.SaveChangesAsync();

        var statistics = await new TicketRepository(database.Context).GetStatusStatisticsAsync();

        Assert.Equal(
            [Status.New, Status.InProgress, Status.Resolved, Status.Closed],
            statistics.Select(item => item.Status));
        Assert.Equal(["New", "InProgress", "Resolved", "Closed"], statistics.Select(item => item.StatusName));
        Assert.Equal([2, 1, 0, 1], statistics.Select(item => item.TicketCount));
    }

    [Fact]
    public async Task GetStatusStatisticsAsync_EmptyDatabaseReturnsZeroForEveryStatus()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync();

        var statistics = await new TicketRepository(database.Context).GetStatusStatisticsAsync();

        Assert.Equal(4, statistics.Count);
        Assert.All(statistics, item => Assert.Equal(0, item.TicketCount));
    }

    private static Ticket CreateTicket(Status status) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Statistics integration test",
        Description = "Status statistics test ticket",
        CategoryId = 1,
        Priority = Priority.Medium,
        Status = status,
        CreatedAt = new DateTimeOffset(2026, 12, 11, 0, 0, 0, TimeSpan.Zero)
    };
}
