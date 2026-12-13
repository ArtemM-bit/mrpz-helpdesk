using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;
using Support.Api.Services;

namespace Support.IntegrationTests;

[Collection("PostgreSQL integration tests")]
public sealed class TicketSearchPostgreSqlTests
{
    [Fact]
    public async Task ChangePriorityAsync_PersistsPriorityInPostgreSql()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync();
        var ticket = CreateTicket("Priority persistence", Id(1));
        database.Context.Tickets.Add(ticket);
        await database.Context.SaveChangesAsync();

        var service = new TicketPriorityService(new TicketRepository(database.Context));
        var result = await service.ChangePriorityAsync(
            ticket.Id,
            new ChangeTicketPriorityRequest { Priority = (int)Priority.Critical });
        var persistedTicket = await new TicketRepository(database.Context).GetByIdAsync(ticket.Id);

        Assert.True(result.IsSuccessful);
        Assert.Equal(Priority.Critical, result.Ticket?.Priority);
        Assert.NotNull(persistedTicket);
        Assert.Equal(Priority.Critical, persistedTicket.Priority);
    }

    [Fact]
    public async Task EmptyDatabase_HasZeroStatistics()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync();

        var statistics = await new TicketRepository(database.Context).GetCategoryStatisticsAsync();

        Assert.Equal(5, statistics.Count);
        Assert.All(statistics, category => Assert.Equal(0, category.TicketCount));
        Assert.Equal(0, statistics.Sum(category => category.TicketCount));
    }

    [Fact]
    public async Task SearchAsync_MatchesUkrainianCasePairs()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync();
        var cases = new[]
        {
            (Upper: "ІКС", Lower: "ікс"),
            (Upper: "ЄКС", Lower: "єкс"),
            (Upper: "ЇКС", Lower: "їкс"),
            (Upper: "ҐКС", Lower: "ґкс")
        };
        var tickets = cases.SelectMany((pair, index) => new[]
        {
            CreateTicket($"{pair.Upper} token {index}", Id(index * 2 + 1)),
            CreateTicket($"{pair.Lower} token {index}", Id(index * 2 + 2))
        }).ToArray();
        database.Context.Tickets.AddRange(tickets);
        await database.Context.SaveChangesAsync();

        var repository = new TicketRepository(database.Context);
        for (var index = 0; index < cases.Length; index++)
        {
            var pair = cases[index];
            var expectedIds = new[] { tickets[index * 2].Id, tickets[index * 2 + 1].Id };
            var lowerSearch = await repository.SearchAsync(new TicketSearchRequest(Search: pair.Lower));
            var upperSearch = await repository.SearchAsync(new TicketSearchRequest(Search: pair.Upper));

            Assert.Equal(expectedIds, lowerSearch.Select(ticket => ticket.Id).Order());
            Assert.Equal(expectedIds, upperSearch.Select(ticket => ticket.Id).Order());
        }
    }

    [Fact]
    public async Task SearchAsync_CombinesStatusPriorityAndCategoryFilters()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync();
        var expected = CreateTicket("ґАНОК цільова заявка", Id(1), Status.New, Priority.High, 1, assigneeId: 2);
        database.Context.Tickets.AddRange(
            expected,
            CreateTicket("ґанок інший статус", Id(2), Status.Closed, Priority.High, 1, assigneeId: 2),
            CreateTicket("ґанок інший пріоритет", Id(3), Status.New, Priority.Low, 1, assigneeId: 2),
            CreateTicket("ґанок інша категорія", Id(4), Status.New, Priority.High, 2, assigneeId: 2),
            CreateTicket("ґанок інший відповідальний", Id(5), Status.New, Priority.High, 1, assigneeId: 1));
        await database.Context.SaveChangesAsync();

        var repository = new TicketRepository(database.Context);
        var upperCaseSearch = await repository.SearchAsync(new TicketSearchRequest(
            Search: "ҐАНОК",
            CategoryId: 1,
            Priority: Priority.High,
            Status: Status.New,
            AssigneeId: 2,
            SortDirection: "asc"));
        var lowerCaseSearch = await repository.SearchAsync(new TicketSearchRequest(
            Search: "ґанок",
            CategoryId: 1,
            Priority: Priority.High,
            Status: Status.New,
            AssigneeId: 2,
            SortDirection: "asc"));

        Assert.Equal([expected.Id], upperCaseSearch.Select(ticket => ticket.Id));
        Assert.Equal([expected.Id], lowerCaseSearch.Select(ticket => ticket.Id));
    }

    [Fact]
    public async Task SearchAsync_FiltersUnassignedAndCombinesWithStatus()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync();
        var unassignedNew = CreateTicket("New unassigned", Id(1), Status.New);
        var unassignedClosed = CreateTicket("Closed unassigned", Id(2), Status.Closed);
        var assignedNew = CreateTicket("New assigned", Id(3), Status.New, assigneeId: 2);
        database.Context.Tickets.AddRange(unassignedNew, unassignedClosed, assignedNew);
        await database.Context.SaveChangesAsync();

        var repository = new TicketRepository(database.Context);
        var all = await repository.SearchAsync(new TicketSearchRequest(OnlyUnassigned: false));
        var unassigned = await repository.SearchAsync(new TicketSearchRequest(OnlyUnassigned: true));
        var unassignedNewResults = await repository.SearchAsync(new TicketSearchRequest(
            Status: Status.New,
            OnlyUnassigned: true));

        Assert.Equal(3, all.Count);
        Assert.Equal([unassignedNew.Id, unassignedClosed.Id], unassigned.Select(ticket => ticket.Id));
        Assert.Equal([unassignedNew.Id], unassignedNewResults.Select(ticket => ticket.Id));
    }

    [Fact]
    public async Task SearchAsync_TreatsLikeSpecialCharactersLiterallyAndReturnsNoResultsForUnknownIds()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync();
        var literalPercent = CreateTicket("Upload 100% done", Id(1));
        var wildcardPercent = CreateTicket("Upload 100x done", Id(2));
        var literalUnderscore = CreateTicket("test_1", Id(3));
        var wildcardUnderscore = CreateTicket("testA1", Id(4));
        var literalBracket = CreateTicket("test[1]", Id(5));
        var wildcardBracket = CreateTicket("test1", Id(6));
        var assignedTicket = CreateTicket("Assigned", Id(7), assigneeId: 1);
        database.Context.Tickets.AddRange(
            literalPercent, wildcardPercent, literalUnderscore, wildcardUnderscore,
            literalBracket, wildcardBracket, assignedTicket);
        await database.Context.SaveChangesAsync();

        var repository = new TicketRepository(database.Context);
        var percentResults = await repository.SearchAsync(new TicketSearchRequest(Search: "100%"));
        var underscoreResults = await repository.SearchAsync(new TicketSearchRequest(Search: "test_1"));
        var bracketResults = await repository.SearchAsync(new TicketSearchRequest(Search: "test[1]"));
        var unknownCategory = await repository.SearchAsync(new TicketSearchRequest(CategoryId: 9999));
        var unknownAssignee = await repository.SearchAsync(new TicketSearchRequest(AssigneeId: 9999));

        Assert.Equal([literalPercent.Id], percentResults.Select(ticket => ticket.Id));
        Assert.Equal([literalUnderscore.Id], underscoreResults.Select(ticket => ticket.Id));
        Assert.Equal([literalBracket.Id], bracketResults.Select(ticket => ticket.Id));
        Assert.Empty(unknownCategory);
        Assert.Empty(unknownAssignee);
    }

    private static Ticket CreateTicket(
        string title,
        Guid id,
        Status status = Status.New,
        Priority priority = Priority.Medium,
        int categoryId = 1,
        int? assigneeId = null) => new()
    {
        Id = id,
        Title = title,
        Description = "Integration test ticket",
        CategoryId = categoryId,
        Priority = priority,
        Status = status,
        CreatedAt = new DateTimeOffset(2026, 1, 15, 10, 30, 0, TimeSpan.Zero),
        AssigneeId = assigneeId
    };

    private static Guid Id(int value) => Guid.Parse($"00000000-0000-0000-0000-{value:D12}");
}
