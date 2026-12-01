using Microsoft.EntityFrameworkCore;

namespace Support.Api.Data;

// Окремий тип контексту дозволяє EF Core вибрати міграції PostgreSQL для спільної моделі Helpdesk.
public sealed class PostgreSqlSupportDbContext(DbContextOptions<PostgreSqlSupportDbContext> options)
    : SupportDbContext(options)
{
}
