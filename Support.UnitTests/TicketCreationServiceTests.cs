using Microsoft.EntityFrameworkCore;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;
using Support.Api.Services;

namespace Support.UnitTests;

// Перевіряє створення заявки через валідатор і репозиторій.
public sealed class TicketCreationServiceTests
{
    // Валідний запит зберігає нормалізовану заявку з серверними полями й повертає її дані.
    [Fact]
    public async Task CreateAsync_ValidRequest_SavesTicketAndReturnsSavedResponse()
    {
        var createdAt = new DateTimeOffset(2026, 2, 20, 14, 30, 0, TimeSpan.Zero);
        await using var context = await CreateContextWithCategoryAsync();
        var repository = new FakeTicketRepository();
        var service = CreateService(context, repository, createdAt);
        var request = ValidRequest();

        var result = await service.CreateAsync(request);

        // Результат містить DTO, а FakeTicketRepository дає змогу окремо перевірити переданий на збереження запис.
        Assert.True(result.IsValid);
        Assert.NotNull(result.Ticket);
        Assert.NotEqual(Guid.Empty, result.Ticket.Id);
        Assert.Equal(request.Title, result.Ticket.Title);
        Assert.Equal(request.Description, result.Ticket.Description);
        Assert.Equal(request.CategoryId, result.Ticket.CategoryId);
        Assert.Equal(request.Priority, result.Ticket.Priority);
        Assert.Equal(Status.New, result.Ticket.Status);
        Assert.Equal(createdAt, result.Ticket.CreatedAt);
        Assert.Equal(TimeSpan.Zero, result.Ticket.CreatedAt.Offset);

        var savedTicket = Assert.Single(repository.AddedTickets);
        Assert.Equal(result.Ticket.Id, savedTicket.Id);
        Assert.Equal(Status.New, savedTicket.Status);
        Assert.Equal(createdAt, savedTicket.CreatedAt);
    }

    // Помилки повертаються за полями, а список збережених заявок залишається порожнім.
    [Fact]
    public async Task CreateAsync_InvalidRequest_ReturnsFieldErrorsWithoutSavingTicket()
    {
        await using var context = await CreateContextWithCategoryAsync();
        var repository = new FakeTicketRepository();
        var service = CreateService(context, repository, new DateTimeOffset(2026, 2, 20, 14, 30, 0, TimeSpan.Zero));
        var request = ValidRequest() with { Title = "   " };

        var result = await service.CreateAsync(request);

        // Перевіряємо помилку поля Title й те, що репозиторій не отримав заявки на збереження.
        Assert.False(result.IsValid);
        Assert.Null(result.Ticket);
        Assert.Contains(nameof(CreateTicketRequest.Title), result.Errors.Keys);
        Assert.Empty(repository.AddedTickets);
    }

    // Підключає реальний валідатор, переданий репозиторій і контрольований час.
    private static ITicketCreationService CreateService(
        SupportDbContext context,
        ITicketRepository repository,
        DateTimeOffset createdAt)
    {
        var validator = new CreateTicketRequestValidator(context);
        return new TicketCreationService(repository, validator, new FixedClock(createdAt));
    }

    // Повертає валідний запит для перевірки створення.
    private static CreateTicketRequest ValidRequest() => new()
    {
        Title = "Printer issue",
        Description = "The printer is not working.",
        CategoryId = 1,
        Priority = Priority.High
    };

    // Створює ізольований контекст, у якому валідатор може знайти категорію.
    private static async Task<SupportDbContext> CreateContextWithCategoryAsync()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var context = new SupportDbContext(options);
        await context.Database.EnsureCreatedAsync();
        return context;
    }

    // Дає тесту точний очікуваний час створення.
    private sealed class FixedClock(DateTimeOffset utcNow) : IClock
    {
        public DateTimeOffset UtcNow { get; } = utcNow;
    }

    // Збирає передані на збереження заявки у списку.
    private sealed class FakeTicketRepository : ITicketRepository
    {
        public List<Ticket> AddedTickets { get; } = [];

        // Фіксує заявку, яку сервіс передав репозиторію.
        public Task AddAsync(Ticket ticket, CancellationToken cancellationToken = default)
        {
            AddedTickets.Add(ticket);
            return Task.CompletedTask;
        }

        // Шукає заявку за ID серед заявок, які вже передали в AddAsync.
        public Task<Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(AddedTickets.SingleOrDefault(ticket => ticket.Id == id));
        }

        // Імітує відсутність заявки для призначення.
        public Task<Ticket?> GetForAssignmentAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Ticket?>(null);

        // Повертає порожню вибірку, оскільки ці тести не використовують пошук.
        public Task<IReadOnlyList<Ticket>> SearchAsync(
            TicketSearchRequest search,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Ticket>>([]);

        // Викидає виняток, якщо тест несподівано запитує статистику.
        public Task<IReadOnlyList<CategoryStatisticsResponse>> GetCategoryStatisticsAsync(
            CancellationToken cancellationToken = default) => throw new NotImplementedException();

        public Task<IReadOnlyList<StatusStatisticsResponse>> GetStatusStatisticsAsync(
            CancellationToken cancellationToken = default) => throw new NotImplementedException();

        // Імітує відсутність користувача.
        public Task<User?> GetUserByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult<User?>(null);

        // Імітує додавання коментаря без запису в базу.
        public Task AddCommentAsync(TicketComment comment, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        // Повертає порожній список коментарів.
        public Task<IReadOnlyList<TicketComment>> GetCommentsByTicketIdAsync(
            Guid ticketId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TicketComment>>([]);

        // Імітує збереження змін без доступу до бази.
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
