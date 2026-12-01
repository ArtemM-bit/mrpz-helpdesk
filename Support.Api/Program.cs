using Microsoft.EntityFrameworkCore;
using Support.Api;
using Support.Api.Data;
using Support.Api.Services;

// Створюється об'єкт builder, у якому зберігається інформація про зареєстровані залежності.
var builder = WebApplication.CreateBuilder(args);

// Параметр SupportDatabase можна задати у конфігурації або через змінну середовища.
var supportDatabaseConnection = builder.Configuration.GetConnectionString("SupportDatabase");
if (string.IsNullOrWhiteSpace(supportDatabaseConnection))
{
    throw new InvalidOperationException(
        "ConnectionStrings:SupportDatabase не задана. Укажите строку подключения в конфигурации " +
        "или через переменную окружения ConnectionStrings__SupportDatabase.");
}

// Реєструємо контролери, документацію API, контекст SQL Server і прикладні сервіси.
builder.Services.AddControllers();
builder.Services.AddOpenApi(options => options.AddOperationTransformer(TicketOpenApiTransformer.TransformAsync));
builder.Services.AddDbContext<SupportDbContext>(options => options.UseSqlServer(supportDatabaseConnection));
builder.Services.AddApplicationServices();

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

// Налаштовуємо HTTP-конвеєр і підключаємо маршрути контролерів перед запуском сервера.
app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
