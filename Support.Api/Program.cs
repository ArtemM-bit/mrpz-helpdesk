using Microsoft.EntityFrameworkCore;
using Npgsql;
using Support.Api;
using Support.Api.Data;
using Support.Api.Services;

// Створюється об'єкт builder, у якому зберігається інформація про зареєстровані залежності.
var builder = WebApplication.CreateBuilder(args);

// Реєструємо контролери, документацію API і прикладні сервіси.
builder.Services.AddControllers();
builder.Services.AddOpenApi(options => options.AddOperationTransformer(TicketOpenApiTransformer.TransformAsync));
builder.Services.AddApplicationServices();

// Контейнери використовують PostgreSQL, а локальний профіль за замовчуванням використовує SQL Server.
switch (builder.Configuration["DatabaseProvider"] ?? "SqlServer")
{
    case "PostgreSQL":
        var postgres = builder.Configuration.GetRequiredSection("PostgreSQL");
        // Npgsql коректно екранує спеціальні символи у значеннях, зокрема в паролі.
        var postgresConnection = new NpgsqlConnectionStringBuilder
        {
            Host = postgres.GetRequiredSection("Host").Value!,
            Database = postgres.GetRequiredSection("Database").Value!,
            Username = postgres.GetRequiredSection("Username").Value!,
            Password = postgres.GetRequiredSection("Password").Value!
        };
        builder.Services.AddDbContext<PostgreSqlSupportDbContext>(options =>
            options.UseNpgsql(postgresConnection.ConnectionString));
        builder.Services.AddScoped<SupportDbContext>(services =>
            services.GetRequiredService<PostgreSqlSupportDbContext>());
        break;

    case "SqlServer":
        var sqlServerConnection = builder.Configuration.GetConnectionString("SupportDatabase");
        if (string.IsNullOrWhiteSpace(sqlServerConnection))
        {
            throw new InvalidOperationException(
                "Задайте рядок підключення SQL Server через ConnectionStrings__SupportDatabase.");
        }

        builder.Services.AddDbContext<SupportDbContext>(options => options.UseSqlServer(sqlServerConnection));
        break;

    default:
        throw new InvalidOperationException("DatabaseProvider має бути SqlServer або PostgreSQL.");
}

// створюємо dependency injection контейнер
var app = builder.Build();

// Застосовуємо міграції під час запуску. Окрема область керує часом життя контексту БД.
await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<SupportDbContext>();
    await dbContext.Database.MigrateAsync();
}

// JSON-схема OpenAPI та Swagger UI доступні в середовищі розробки.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("../openapi/v1.json", "Support Helpdesk API v1");
        options.DocumentTitle = "Support Helpdesk API — Swagger UI";
    });
}

// У Docker Compose навчальний API доступний через HTTP на локальному порту.
if (app.Configuration.GetValue("HttpsRedirection:Enabled", true))
{
    app.UseHttpsRedirection();
}

app.UseAuthorization();

app.MapControllers();

app.Run();
