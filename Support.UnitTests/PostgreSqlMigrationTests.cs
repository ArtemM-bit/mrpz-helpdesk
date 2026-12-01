using Microsoft.EntityFrameworkCore;
using Support.Api.Data;

namespace Support.UnitTests;

public sealed class PostgreSqlMigrationTests
{
    [Fact]
    public void Current_model_matches_postgresql_migrations_without_connecting_to_database()
    {
        var options = new DbContextOptionsBuilder<PostgreSqlSupportDbContext>()
            .UseNpgsql("Host=db;Database=supportdb;Username=support")
            .Options;

        using var dbContext = new PostgreSqlSupportDbContext(options);

        Assert.Contains("20261201120000_InitialPostgreSql", dbContext.Database.GetMigrations());
        Assert.DoesNotContain("20261111201153_CreateTicketAndCategory", dbContext.Database.GetMigrations());
        Assert.False(dbContext.Database.HasPendingModelChanges());
    }
}
