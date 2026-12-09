using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;

namespace Support.IntegrationTests;

// Перевіряє SQL-пошук і статистику на SQL Server із тими самими правилами порівняння тексту, що й у базі API.
public sealed class TicketSearchSqlServerTests
{
    // Після очищення заявок усі п’ять початкових категорій мають нульову кількість.
    [Fact]
    public async Task EmptyDatabase_HasZeroStatistics()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();

        var statistics = await new TicketRepository(database.Context).GetCategoryStatisticsAsync();

        Assert.Equal(5, statistics.Count);
        Assert.All(statistics, category => Assert.Equal(0, category.TicketCount));
        Assert.Equal(0, statistics.Sum(category => category.TicketCount));
    }

    // Перевіряє, що І/і, Є/є, Ї/ї та Ґ/ґ збігаються для пошуку в обох регістрах.
    [Fact]
    public async Task SearchAsync_MatchesUkrainianCasePairsUsingApiDatabaseCollation()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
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

    // Лише одна заявка відповідає тексту, категорії, статусу, пріоритету та відповідальному одночасно.
    [Fact]
    public async Task SearchAsync_CombinesStatusPriorityAndCategoryFilters()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var expected = CreateTicket("ґАНОК цільова заявка", Id(1), Status.New, Priority.High, 1, assigneeId: 2);
        database.Context.Tickets.AddRange(
            expected,
            CreateTicket("ґанок інший статус", Id(2), Status.Closed, Priority.High, 1, assigneeId: 2),
            CreateTicket("ґанок інший пріоритет", Id(3), Status.New, Priority.Low, 1, assigneeId: 2),
            CreateTicket("ґанок інша категорія", Id(4), Status.New, Priority.High, 2, assigneeId: 2),
            CreateTicket("ґанок інший відповідальний", Id(5), Status.New, Priority.High, 1, assigneeId: 1));
        await database.Context.SaveChangesAsync();

        var repository = new TicketRepository(database.Context);
        // У двох запитах змінюється лише регістр тексту. SQL Server має повернути однакові ID за тих самих фільтрів.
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

    // Реальний SQL-запит шукає символи LIKE буквально. Невідомі ID категорії та працівника дають порожню вибірку.
    [Fact]
    public async Task SearchAsync_TreatsLikeSpecialCharactersLiterallyAndReturnsNoResultsForUnknownIds()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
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

    // Створює запис з потрібними умовами пошуку і фіксованим часом.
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

    // Перетворює число на передбачуваний UUID для порівняння вибірок.
    private static Guid Id(int value) => Guid.Parse($"00000000-0000-0000-0000-{value:D12}");

    // Готує окрему тестову базу й обмежує операції очищення базою SupportDbTests.
    private sealed class SqlServerTestDatabase : IAsyncDisposable
    {
        private const string TestDatabaseName = "SupportDbTests";
        private const string ProductionDatabaseName = "SupportDb";
        private readonly string _connectionString;

        // Прив’язує контекст і рядок підключення до підготовленої тестової бази.
        private SqlServerTestDatabase(SupportDbContext context, string connectionString)
        {
            Context = context;
            _connectionString = connectionString;
        }

        public SupportDbContext Context { get; }

        // Звіряє параметри бази, застосовує міграції та очищає дані між тестами.
        public static async Task<SqlServerTestDatabase> CreateAsync()
        {
            var connectionString = GetTestConnectionString();
            EnsureTestDatabaseOnly(connectionString);
            await EnsureTestDatabaseCollationAsync(connectionString);

            var options = new DbContextOptionsBuilder<SupportDbContext>()
                .UseSqlServer(connectionString)
                .Options;
            var context = new SupportDbContext(options);
            await context.Database.MigrateAsync();
            await ClearTestDataAsync(context, connectionString);

            return new SqlServerTestDatabase(context, connectionString);
        }

        // Звільняє контекст EF Core після завершення тесту.
        public async ValueTask DisposeAsync() => await Context.DisposeAsync();

        // Бере окремий рядок підключення або підставляє назву тестової бази в рядок API.
        private static string GetTestConnectionString()
        {
            var configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.Development.json", optional: true)
                .AddEnvironmentVariables()
                .Build();

            var explicitTestConnection = configuration.GetConnectionString("SupportDatabaseTests");
            if (!string.IsNullOrWhiteSpace(explicitTestConnection))
            {
                return explicitTestConnection;
            }

            var apiConnection = configuration.GetConnectionString("SupportDatabase")
                ?? throw new InvalidOperationException(
                    "Set ConnectionStrings:SupportDatabaseTests or provide the Support.Api SupportDatabase connection string.");
            var builder = new SqlConnectionStringBuilder(apiConnection)
            {
                InitialCatalog = TestDatabaseName
            };
            return builder.ConnectionString;
        }

        // Перевіряє назву цільової бази перед операціями підготовки та очищення.
        private static void EnsureTestDatabaseOnly(string connectionString)
        {
            var databaseName = new SqlConnectionStringBuilder(connectionString).InitialCatalog;
            if (!string.Equals(databaseName, TestDatabaseName, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Integration tests are restricted to '{TestDatabaseName}', not '{databaseName}'.");
            }

            if (string.Equals(databaseName, ProductionDatabaseName, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Integration tests cannot run against SupportDb.");
            }
        }

        // Створює тестову базу з collation бази API або перевіряє збіг у наявній базі.
        private static async Task EnsureTestDatabaseCollationAsync(string testConnectionString)
        {
            EnsureTestDatabaseOnly(testConnectionString);
            var masterBuilder = new SqlConnectionStringBuilder(testConnectionString)
            {
                InitialCatalog = "master"
            };

            await using var connection = new SqlConnection(masterBuilder.ConnectionString);
            await connection.OpenAsync();
            var supportCollation = await GetDatabaseCollationAsync(connection, ProductionDatabaseName)
                ?? throw new InvalidOperationException(
                    $"Cannot read the collation of '{ProductionDatabaseName}' to match the API database.");
            var testCollation = await GetDatabaseCollationAsync(connection, TestDatabaseName);

            if (testCollation is null)
            {
                await using var validateCollation = connection.CreateCommand();
                validateCollation.CommandText = "SELECT 1 FROM sys.fn_helpcollations() WHERE name = @collation";
                validateCollation.Parameters.AddWithValue("@collation", supportCollation);
                if (await validateCollation.ExecuteScalarAsync() is null)
                {
                    throw new InvalidOperationException(
                        $"'{ProductionDatabaseName}' collation '{supportCollation}' is not supported by this SQL Server instance.");
                }

                await using var createDatabase = connection.CreateCommand();
                createDatabase.CommandText = $"CREATE DATABASE [SupportDbTests] COLLATE {supportCollation}";
                await createDatabase.ExecuteNonQueryAsync();
                return;
            }

            if (!string.Equals(testCollation, supportCollation, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"'{TestDatabaseName}' collation '{testCollation}' must match '{ProductionDatabaseName}' collation '{supportCollation}'.");
            }
        }

        // Отримує правила порівняння тексту через параметризований SQL-запит.
        private static async Task<string?> GetDatabaseCollationAsync(SqlConnection connection, string databaseName)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT CONVERT(nvarchar(128), DATABASEPROPERTYEX(@databaseName, N'Collation'))";
            command.Parameters.AddWithValue("@databaseName", databaseName);
            var collation = await command.ExecuteScalarAsync();
            return collation is string value ? value : null;
        }

        // Видаляє спочатку залежні коментарі, потім заявки. Початкові категорії й користувачі залишаються для тестів.
        private static async Task ClearTestDataAsync(SupportDbContext context, string connectionString)
        {
            EnsureTestDatabaseOnly(connectionString);
            context.ChangeTracker.Clear();
            context.TicketComments.RemoveRange(await context.TicketComments.ToListAsync());
            context.Tickets.RemoveRange(await context.Tickets.ToListAsync());
            await context.SaveChangesAsync();
        }
    }
}
