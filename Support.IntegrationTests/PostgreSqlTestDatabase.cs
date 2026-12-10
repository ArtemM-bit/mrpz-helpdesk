using Microsoft.EntityFrameworkCore;
using Npgsql;
using Support.Api.Data;

namespace Support.IntegrationTests;

[CollectionDefinition("PostgreSQL integration tests", DisableParallelization = true)]
public sealed class PostgreSqlIntegrationTestCollection
{
}

internal sealed class PostgreSqlTestDatabase : IAsyncDisposable
{
    private const string TestDatabaseName = "supportdbtests";

    private PostgreSqlTestDatabase(SupportDbContext context)
    {
        Context = context;
    }

    public SupportDbContext Context { get; }

    public static async Task<PostgreSqlTestDatabase> CreateAsync()
    {
        var connectionString = GetTestConnectionString();
        await EnsureTestDatabaseExistsAsync(connectionString);

        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        var context = new SupportDbContext(options);
        await context.Database.MigrateAsync();
        await ClearTestDataAsync(context);

        return new PostgreSqlTestDatabase(context);
    }

    public async ValueTask DisposeAsync() => await Context.DisposeAsync();

    private static string GetTestConnectionString()
    {
        var portValue = Environment.GetEnvironmentVariable("PostgreSQL__Port");
        var port = string.IsNullOrWhiteSpace(portValue)
            ? 5432
            : int.TryParse(portValue, out var parsedPort) && parsedPort is > 0 and <= 65535
                ? parsedPort
                : throw new InvalidOperationException("PostgreSQL__Port must be a valid TCP port.");
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = GetRequiredSetting("PostgreSQL__Host"),
            Port = port,
            Database = TestDatabaseName,
            Username = GetRequiredSetting("PostgreSQL__Username"),
            Password = GetRequiredSetting("PostgreSQL__Password")
        };

        return builder.ConnectionString;
    }

    private static async Task EnsureTestDatabaseExistsAsync(string testConnectionString)
    {
        var adminBuilder = new NpgsqlConnectionStringBuilder(testConnectionString)
        {
            Database = "postgres"
        };

        await using var connection = new NpgsqlConnection(adminBuilder.ConnectionString);
        await connection.OpenAsync();

        await using var existsCommand = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM pg_database WHERE datname = @databaseName)",
            connection);
        existsCommand.Parameters.AddWithValue("databaseName", TestDatabaseName);
        if (Equals(await existsCommand.ExecuteScalarAsync(), true))
        {
            return;
        }

        await using var createCommand = new NpgsqlCommand("CREATE DATABASE \"supportdbtests\"", connection);
        await createCommand.ExecuteNonQueryAsync();
    }

    private static async Task ClearTestDataAsync(SupportDbContext context)
    {
        context.ChangeTracker.Clear();
        context.TicketComments.RemoveRange(await context.TicketComments.ToListAsync());
        context.Tickets.RemoveRange(await context.Tickets.ToListAsync());
        await context.SaveChangesAsync();
    }

    private static string GetRequiredSetting(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidOperationException($"Set the {name} environment variable to run PostgreSQL integration tests.");
    }
}
