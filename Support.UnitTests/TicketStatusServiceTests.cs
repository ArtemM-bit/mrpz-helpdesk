using Microsoft.EntityFrameworkCore;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;
using Support.Api.Services;

namespace Support.UnitTests;

// Перевіряє життєвий цикл заявки та збереження часу вирішення.
public sealed class TicketStatusServiceTests
{
    // Фіксує час, який сервіс має записати під час переходу в Resolved.
    private static readonly DateTimeOffset ResolvedAt = new(2026, 11, 20, 12, 30, 0, TimeSpan.Zero);

    // Послідовні переходи зберігаються, а закриття залишає дату вирішення.
    [Fact]
    public async Task ChangeStatusAsync_AllowedTransitions_PersistStatusAndResolvedAt()
    {
        var databaseName = Guid.NewGuid().ToString();
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;
        var ticket = CreateTicket(Status.New, assigneeId: 7);

        await using (var setupContext = new SupportDbContext(options))
        {
            await setupContext.Database.EnsureCreatedAsync();
            setupContext.Tickets.Add(ticket);
            await setupContext.SaveChangesAsync();
        }

        TicketStatusResult inProgress;
        TicketStatusResult resolved;
        TicketStatusResult closed;
        await using (var updateContext = new SupportDbContext(options))
        {
            var service = new TicketStatusService(new TicketRepository(updateContext), new FixedClock(ResolvedAt));
            var ticketId = ticket.Id;

            inProgress = await service.ChangeStatusAsync(ticketId, new ChangeTicketStatusRequest(Status.InProgress));
            resolved = await service.ChangeStatusAsync(ticketId, new ChangeTicketStatusRequest(Status.Resolved));
            closed = await service.ChangeStatusAsync(ticketId, new ChangeTicketStatusRequest(Status.Closed));
        }

        await using var readContext = new SupportDbContext(options);
        var savedTicket = await new TicketRepository(readContext).GetByIdAsync(ticket.Id);

        Assert.True(inProgress.IsSuccessful);
        Assert.Equal(Status.InProgress, inProgress.Ticket?.Status);
        Assert.Null(inProgress.Ticket?.ResolvedAt);
        Assert.True(resolved.IsSuccessful);
        Assert.Equal(Status.Resolved, resolved.Ticket?.Status);
        Assert.Equal(ResolvedAt, resolved.Ticket?.ResolvedAt);
        Assert.True(closed.IsSuccessful);
        Assert.Equal(Status.Closed, closed.Ticket?.Status);
        Assert.Equal(ResolvedAt, closed.Ticket?.ResolvedAt);
        Assert.NotNull(savedTicket);
        Assert.Equal(Status.Closed, savedTicket.Status);
        Assert.Equal(ResolvedAt, savedTicket.ResolvedAt);
    }

    // Кожна дозволена пара статусів змінює заявку та викликає збереження.
    [Theory]
    [InlineData(Status.New, Status.InProgress)]
    [InlineData(Status.InProgress, Status.Resolved)]
    [InlineData(Status.Resolved, Status.Closed)]
    public async Task ChangeStatusAsync_AllowedTransition_ChangesAndSaves(
        Status currentStatus,
        Status targetStatus)
    {
        var originalResolvedAt = ResolvedAt.AddDays(-1);
        var ticket = CreateTicket(currentStatus, assigneeId: 7);
        ticket.ResolvedAt = originalResolvedAt;
        var repository = new FakeTicketRepository(ticket);
        var service = new TicketStatusService(repository, new FixedClock(ResolvedAt));

        var result = await service.ChangeStatusAsync(ticket.Id, new ChangeTicketStatusRequest(targetStatus));

        Assert.True(result.IsSuccessful);
        Assert.Equal(TicketStatusError.None, result.Error);
        Assert.Equal(targetStatus, result.Ticket?.Status);
        Assert.Equal(targetStatus == Status.Resolved ? ResolvedAt : originalResolvedAt, ticket.ResolvedAt);
        Assert.Equal(1, repository.SaveCount);
    }

    // Повтор, пропуск етапу та зворотний перехід залишають збережений стан без змін.
    [Theory]
    [InlineData(Status.New, Status.New, TicketStatusError.InvalidTransition)]
    [InlineData(Status.New, Status.Resolved, TicketStatusError.InvalidTransition)]
    [InlineData(Status.New, Status.Closed, TicketStatusError.InvalidTransition)]
    [InlineData(Status.InProgress, Status.New, TicketStatusError.InvalidTransition)]
    [InlineData(Status.InProgress, Status.InProgress, TicketStatusError.InvalidTransition)]
    [InlineData(Status.InProgress, Status.Closed, TicketStatusError.InvalidTransition)]
    [InlineData(Status.Resolved, Status.New, TicketStatusError.InvalidTransition)]
    [InlineData(Status.Resolved, Status.InProgress, TicketStatusError.InvalidTransition)]
    [InlineData(Status.Resolved, Status.Resolved, TicketStatusError.InvalidTransition)]
    [InlineData(Status.Closed, Status.New, TicketStatusError.InvalidTransition)]
    [InlineData(Status.Closed, Status.InProgress, TicketStatusError.InvalidTransition)]
    [InlineData(Status.Closed, Status.Resolved, TicketStatusError.InvalidTransition)]
    [InlineData(Status.Closed, Status.Closed, TicketStatusError.InvalidTransition)]
    public async Task ChangeStatusAsync_RejectedTransition_DoesNotChangeOrSave(
        Status currentStatus,
        Status targetStatus,
        TicketStatusError expectedError)
    {
        var originalResolvedAt = ResolvedAt.AddDays(-1);
        var ticket = CreateTicket(currentStatus, assigneeId: currentStatus == Status.New ? null : 7);
        ticket.ResolvedAt = originalResolvedAt;
        var repository = new FakeTicketRepository(ticket);
        var service = new TicketStatusService(repository, new FixedClock(ResolvedAt));

        var result = await service.ChangeStatusAsync(ticket.Id, new ChangeTicketStatusRequest(targetStatus));

        Assert.Equal(expectedError, result.Error);
        Assert.Null(result.Ticket);
        Assert.Equal(currentStatus, ticket.Status);
        Assert.Equal(originalResolvedAt, ticket.ResolvedAt);
        Assert.Equal(0, repository.SaveCount);
    }

    // Для переходу до роботи потрібен відповідальний.
    [Fact]
    public async Task ChangeStatusAsync_NewToInProgress_WithoutAssignee_DoesNotChangeOrSave()
    {
        var originalResolvedAt = ResolvedAt.AddDays(-1);
        var ticket = CreateTicket(Status.New, assigneeId: null);
        ticket.ResolvedAt = originalResolvedAt;
        var repository = new FakeTicketRepository(ticket);
        var service = new TicketStatusService(repository, new FixedClock(ResolvedAt));

        var result = await service.ChangeStatusAsync(
            ticket.Id,
            new ChangeTicketStatusRequest(Status.InProgress));

        Assert.Equal(TicketStatusError.AssigneeRequired, result.Error);
        Assert.Null(result.Ticket);
        Assert.Equal(Status.New, ticket.Status);
        Assert.Equal(originalResolvedAt, ticket.ResolvedAt);
        Assert.Equal(0, repository.SaveCount);
    }

    // Значення поза переліком статусів відхиляється до зміни заявки.
    [Fact]
    public async Task ChangeStatusAsync_UnknownStatus_DoesNotChangeOrSave()
    {
        var ticket = CreateTicket(Status.InProgress, assigneeId: 7);
        ticket.ResolvedAt = ResolvedAt.AddDays(-1);
        var repository = new FakeTicketRepository(ticket);
        var service = new TicketStatusService(repository, new FixedClock(ResolvedAt));

        var result = await service.ChangeStatusAsync(ticket.Id, new ChangeTicketStatusRequest((Status)999));

        Assert.Equal(TicketStatusError.InvalidStatus, result.Error);
        Assert.Equal(Status.InProgress, ticket.Status);
        Assert.Equal(ResolvedAt.AddDays(-1), ticket.ResolvedAt);
        Assert.Equal(0, repository.SaveCount);
    }

    // Для відсутньої заявки повертається TicketNotFound без збереження.
    [Fact]
    public async Task ChangeStatusAsync_MissingTicket_ReturnsNotFoundWithoutSaving()
    {
        var repository = new FakeTicketRepository(CreateTicket(Status.New, assigneeId: 7));
        var service = new TicketStatusService(repository, new FixedClock(ResolvedAt));

        var result = await service.ChangeStatusAsync(Guid.NewGuid(), new ChangeTicketStatusRequest(Status.InProgress));

        Assert.Equal(TicketStatusError.TicketNotFound, result.Error);
        Assert.Equal(0, repository.SaveCount);
    }

    // Готує заявку у вказаному статусі з відповідальним або без нього.
    private static Ticket CreateTicket(Status status, int? assigneeId) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Заявка",
        Description = "Опис заявки",
        CategoryId = 1,
        Priority = Priority.High,
        Status = status,
        CreatedAt = ResolvedAt.AddDays(-3),
        AssigneeId = assigneeId
    };

    // Підміняє системний час вирішення контрольованим значенням.
    private sealed class FixedClock(DateTimeOffset utcNow) : IClock
    {
        public DateTimeOffset UtcNow { get; } = utcNow;
    }

    // Повертає підготовлену заявку й рахує виклики збереження.
    private sealed class FakeTicketRepository(Ticket ticket) : ITicketRepository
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

        // Рахує виклики збереження переходів між статусами.
        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.CompletedTask;
        }
    }
}
