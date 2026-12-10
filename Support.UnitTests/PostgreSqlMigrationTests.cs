using Microsoft.EntityFrameworkCore;
using Support.Api.Data;

namespace Support.UnitTests;

public sealed class PostgreSqlMigrationTests
{
    [Fact]
    public void Current_model_matches_postgresql_migrations_without_connecting_to_database()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseNpgsql("Host=db;Database=supportdb;Username=support")
            .Options;

        using var dbContext = new SupportDbContext(options);

        Assert.Equal(["20261201120000_InitialPostgreSql"], dbContext.Database.GetMigrations());
        Assert.False(dbContext.Database.HasPendingModelChanges());
    }
}
