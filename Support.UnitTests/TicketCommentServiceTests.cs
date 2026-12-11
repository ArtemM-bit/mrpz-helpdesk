using Microsoft.EntityFrameworkCore;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;
using Support.Api.Services;

namespace Support.UnitTests;

// Перевіряє правила додавання коментарів і порядок їх читання.
public sealed class TicketCommentServiceTests
{
    // Фіксує час для перевірки серверної дати створення.
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 1, 10, 15, 0, TimeSpan.Zero);

    // Після повторного читання коментар містить очищений текст, поточного автора і серверний час.
    [Fact]
    public async Task CreateAsync_ValidRequest_PersistsTrimmedTextAuthorAndTime()
    {
        var options = CreateOptions();
        var ticket = CreateTicket();

        await using (var setupContext = new SupportDbContext(options))
        {
            await setupContext.Database.EnsureCreatedAsync();
            setupContext.Tickets.Add(ticket);
            await setupContext.SaveChangesAsync();
        }

        TicketCommentResult result;
        await using (var createContext = new SupportDbContext(options))
        {
            var service = new TicketCommentService(
                new TicketRepository(createContext),
                new FakeCurrentUserContext("1"),
                new FixedClock(CreatedAt));

            result = await service.CreateAsync(ticket.Id, new CreateCommentRequest("  Пояснення учасника  "));
        }

        await using var readContext = new SupportDbContext(options);
        var savedComments = await new TicketRepository(readContext).GetCommentsByTicketIdAsync(ticket.Id);

        Assert.True(result.IsSuccessful);
        Assert.NotNull(result.Comment);
        Assert.Equal("Пояснення учасника", result.Comment.Text);
        Assert.Equal(1, result.Comment.AuthorId);
        Assert.Equal(CreatedAt, result.Comment.CreatedAt);
        var savedComment = Assert.Single(savedComments);
        Assert.Equal(result.Comment.Id, savedComment.Id);
        Assert.Equal(result.Comment.Text, savedComment.Text);
        Assert.Equal(result.Comment.AuthorId, savedComment.AuthorId);
        Assert.Equal(result.Comment.CreatedAt, savedComment.CreatedAt);
    }

    // Текст із 2000 символів після Trim уміщується в допустиму межу.
    [Fact]
    public async Task CreateAsync_MaximumTrimmedLength_IsAccepted()
    {
        var ticket = CreateTicket();
        var repository = new FakeTicketRepository(ticket, new User { Id = 1 });
        var service = CreateService(repository, "1");

        var result = await service.CreateAsync(ticket.Id, new CreateCommentRequest($" {new string('x', 2000)} "));

        Assert.True(result.IsSuccessful);
        Assert.Equal(new string('x', 2000), result.Comment?.Text);
        Assert.Equal(1, repository.SaveCount);
    }

    // Коментар з одним символом має зберегтися.
    [Fact]
    public async Task CreateAsync_OneCharacter_IsAccepted()
    {
        var ticket = CreateTicket();
        var repository = new FakeTicketRepository(ticket, new User { Id = 1 });
        var service = CreateService(repository, "1");

        var result = await service.CreateAsync(ticket.Id, new CreateCommentRequest("x"));

        Assert.True(result.IsSuccessful);
        Assert.Equal("x", result.Comment?.Text);
        Assert.Equal(1, repository.SaveCount);
    }

    // Порожній або задовгий після Trim текст не зберігається.
    [Theory]
    [MemberData(nameof(InvalidTexts))]
    public async Task CreateAsync_InvalidText_DoesNotSave(string text)
    {
        var ticket = CreateTicket();
        var repository = new FakeTicketRepository(ticket, new User { Id = 1 });
        var service = CreateService(repository, "1");

        var result = await service.CreateAsync(ticket.Id, new CreateCommentRequest(text));

        Assert.Equal(TicketCommentError.InvalidText, result.Error);
        Assert.Null(result.Comment);
        Assert.Equal(0, repository.SaveCount);
    }

    // Набір негативних випадків для перевірки порожнього та надто довгого тексту.
    public static IEnumerable<object[]> InvalidTexts =>
    [
        [" \t\r\n "],
        [new string('x', 2001)],
        [null!]
    ];

    // Коментар до невідомої заявки не створюється.
    [Fact]
    public async Task CreateAsync_MissingTicket_ReturnsNotFoundWithoutSaving()
    {
        var repository = new FakeTicketRepository(CreateTicket(), new User { Id = 1 });
        var service = CreateService(repository, "1");

        var result = await service.CreateAsync(Guid.NewGuid(), new CreateCommentRequest("Коментар"));

        Assert.Equal(TicketCommentError.TicketNotFound, result.Error);
        Assert.Equal(0, repository.SaveCount);
    }

    // Некоректний ID або ID неіснуючого користувача дає AuthorNotFound.
    [Theory]
    [InlineData("not-a-user-id")]
    [InlineData("999")]
    public async Task CreateAsync_MissingOrInvalidAuthor_ReturnsNotFoundWithoutSaving(string userId)
    {
        var ticket = CreateTicket();
        var repository = new FakeTicketRepository(ticket, null);
        var service = CreateService(repository, userId);

        var result = await service.CreateAsync(ticket.Id, new CreateCommentRequest("Коментар"));

        Assert.Equal(TicketCommentError.AuthorNotFound, result.Error);
        Assert.Equal(0, repository.SaveCount);
    }

    // Закрита заявка відхиляє новий коментар.
    [Fact]
    public async Task CreateAsync_ClosedTicket_ReturnsConflictWithoutSaving()
    {
        var ticket = CreateTicket(Status.Closed);
        var repository = new FakeTicketRepository(ticket, new User { Id = 1 });
        var service = CreateService(repository, "1");

        var result = await service.CreateAsync(ticket.Id, new CreateCommentRequest("Коментар"));

        Assert.Equal(TicketCommentError.TicketClosed, result.Error);
        Assert.Equal(0, repository.SaveCount);
    }

    // Репозиторій обмежує вибірку поточною заявкою й сортує за датою та ID.
    [Fact]
    public async Task GetCommentsByTicketIdAsync_FiltersAndOrdersComments()
    {
        var options = CreateOptions();
        var ticketId = Guid.NewGuid();
        var otherTicketId = Guid.NewGuid();
        var sameTime = CreatedAt;
        var expectedIds = new[]
        {
            Guid.Parse("00000000-0000-0000-0000-000000000001"),
            Guid.Parse("00000000-0000-0000-0000-000000000002")
        };

        await using (var setupContext = new SupportDbContext(options))
        {
            await setupContext.Database.EnsureCreatedAsync();
            setupContext.TicketComments.AddRange(
                CreateComment(expectedIds[1], ticketId, sameTime),
                CreateComment(expectedIds[0], ticketId, sameTime),
                CreateComment(Guid.NewGuid(), ticketId, sameTime.AddMinutes(1)),
                CreateComment(Guid.NewGuid(), otherTicketId, sameTime.AddMinutes(-1)));
            await setupContext.SaveChangesAsync();
        }

        await using var readContext = new SupportDbContext(options);
        var comments = await new TicketRepository(readContext).GetCommentsByTicketIdAsync(ticketId);

        Assert.Equal(expectedIds, comments.Take(2).Select(comment => comment.Id));
        Assert.Equal(3, comments.Count);
        Assert.All(comments, comment => Assert.Equal(ticketId, comment.TicketId));
        Assert.Empty(await new TicketRepository(readContext).GetCommentsByTicketIdAsync(Guid.NewGuid()));
    }

    // Виділяє окрему базу InMemory для кожного сценарію збереження.
    private static DbContextOptions<SupportDbContext> CreateOptions() =>
        new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

    // Готує заявку для перевірки дозволеного або забороненого статусу.
    private static Ticket CreateTicket(Status status = Status.New) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Заявка",
        Description = "Опис заявки",
        CategoryId = 1,
        Priority = Priority.High,
        Status = status,
        CreatedAt = CreatedAt
    };

    // Створює коментар із явними ID та датою для перевірки сортування.
    private static TicketComment CreateComment(Guid id, Guid ticketId, DateTimeOffset createdAt) => new()
    {
        Id = id,
        TicketId = ticketId,
        AuthorId = 1,
        Text = "Коментар",
        CreatedAt = createdAt
    };

    // Підключає тестовий репозиторій, користувача й годинник до реального сервісу.
    private static TicketCommentService CreateService(FakeTicketRepository repository, string? userId) =>
        new(repository, new FakeCurrentUserContext(userId), new FixedClock(CreatedAt));

    // Повертає наперед заданий серверний час.
    private sealed class FixedClock(DateTimeOffset utcNow) : IClock
    {
        public DateTimeOffset UtcNow { get; } = utcNow;
    }

    // Передає сервісу заданий тестом ідентифікатор автора.
    private sealed class FakeCurrentUserContext(string? userId) : ICurrentUserContext
    {
        public bool IsAuthenticated => userId is not null;

        public string? UserId { get; } = userId;
    }

    // Повертає задані сутності й рахує додані коментарі без доступу до БД.
    private sealed class FakeTicketRepository(Ticket ticket, User? user) : ITicketRepository
    {
        public int SaveCount { get; private set; }

        // Імітує додавання заявки без запису в базу.
        public Task AddAsync(Ticket value, CancellationToken cancellationToken = default) => Task.CompletedTask;

        // Повертає підготовлену заявку, якщо її ID збігається.
        public Task<Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Ticket?>(ticket.Id == id ? ticket : null);

        // Повертає підготовлену заявку за ID для перевірки змін.
        public Task<Ticket?> GetForAssignmentAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Ticket?>(ticket.Id == id ? ticket : null);

        // Повертає порожню вибірку, оскільки ці тести не використовують пошук.
        public Task<IReadOnlyList<Ticket>> SearchAsync(
            TicketSearchRequest search,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Ticket>>([]);

        // Викидає виняток, якщо тест несподівано запитує статистику.
        public Task<IReadOnlyList<CategoryStatisticsResponse>> GetCategoryStatisticsAsync(
            CancellationToken cancellationToken = default) => throw new NotImplementedException();

        public Task<IReadOnlyList<StatusStatisticsResponse>> GetStatusStatisticsAsync(
            CancellationToken cancellationToken = default) => throw new NotImplementedException();

        // Повертає підготовленого автора, якщо його ID збігається.
        public Task<User?> GetUserByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult<User?>(user?.Id == id ? user : null);

        // Рахує додавання коментарів, щоб тест перевірив виклик збереження.
        public Task AddCommentAsync(TicketComment comment, CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.CompletedTask;
        }

        // Повертає порожній список коментарів.
        public Task<IReadOnlyList<TicketComment>> GetCommentsByTicketIdAsync(
            Guid ticketId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TicketComment>>([]);

        // Імітує збереження змін без доступу до бази.
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
