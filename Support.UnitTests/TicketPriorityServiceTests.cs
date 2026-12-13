using Microsoft.EntityFrameworkCore;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;
using Support.Api.Services;

namespace Support.UnitTests;

public sealed class TicketPriorityServiceTests
{
    [Theory]
    [InlineData(0, Priority.Low)]
    [InlineData(1, Priority.Medium)]
    [InlineData(2, Priority.High)]
    [InlineData(3, Priority.Critical)]
    public async Task ChangePriorityAsync_ValidPriority_PersistsValue(int priorityValue, Priority expectedPriority)
    {
        var options = CreateOptions();
        var ticket = CreateTicket();
        await using (var setupContext = new SupportDbContext(options))
        {
            await setupContext.Database.EnsureCreatedAsync();
            setupContext.Tickets.Add(ticket);
            await setupContext.SaveChangesAsync();
        }

        TicketPriorityResult result;
        await using (var updateContext = new SupportDbContext(options))
        {
            var service = new TicketPriorityService(new TicketRepository(updateContext));
            result = await service.ChangePriorityAsync(
                ticket.Id,
                new ChangeTicketPriorityRequest { Priority = priorityValue });
        }

        await using var readContext = new SupportDbContext(options);
        var persistedTicket = await new TicketRepository(readContext).GetByIdAsync(ticket.Id);

        Assert.True(result.IsSuccessful);
        Assert.Equal(expectedPriority, result.Ticket?.Priority);
        Assert.NotNull(persistedTicket);
        Assert.Equal(expectedPriority, persistedTicket.Priority);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public async Task ChangePriorityAsync_InvalidPriority_DoesNotSave(int priorityValue)
    {
        var options = CreateOptions();
        var ticket = CreateTicket();
        await using var context = new SupportDbContext(options);
        await context.Database.EnsureCreatedAsync();
        context.Tickets.Add(ticket);
        await context.SaveChangesAsync();

        var service = new TicketPriorityService(new TicketRepository(context));
        var result = await service.ChangePriorityAsync(
            ticket.Id,
            new ChangeTicketPriorityRequest { Priority = priorityValue });

        Assert.Equal(TicketPriorityError.InvalidPriority, result.Error);
        Assert.Equal(Priority.Medium, ticket.Priority);
    }

    [Fact]
    public async Task ChangePriorityAsync_MissingPriority_ReturnsInvalidPriority()
    {
        await using var context = new SupportDbContext(CreateOptions());
        var service = new TicketPriorityService(new TicketRepository(context));

        var result = await service.ChangePriorityAsync(Guid.NewGuid(), new ChangeTicketPriorityRequest());

        Assert.Equal(TicketPriorityError.InvalidPriority, result.Error);
    }

    [Fact]
    public async Task ChangePriorityAsync_MissingTicket_ReturnsNotFound()
    {
        await using var context = new SupportDbContext(CreateOptions());
        await context.Database.EnsureCreatedAsync();
        var service = new TicketPriorityService(new TicketRepository(context));

        var result = await service.ChangePriorityAsync(
            Guid.NewGuid(),
            new ChangeTicketPriorityRequest { Priority = (int)Priority.High });

        Assert.Equal(TicketPriorityError.TicketNotFound, result.Error);
    }

    [Fact]
    public async Task ChangePriorityAsync_ClosedTicket_RejectsEvenCurrentPriority()
    {
        var options = CreateOptions();
        var ticket = CreateTicket(Status.Closed, Priority.High);
        await using var context = new SupportDbContext(options);
        await context.Database.EnsureCreatedAsync();
        context.Tickets.Add(ticket);
        await context.SaveChangesAsync();
        var service = new TicketPriorityService(new TicketRepository(context));

        var result = await service.ChangePriorityAsync(
            ticket.Id,
            new ChangeTicketPriorityRequest { Priority = (int)ticket.Priority });

        Assert.Equal(TicketPriorityError.TicketClosed, result.Error);
        Assert.Equal(Priority.High, ticket.Priority);
    }

    [Fact]
    public async Task ChangePriorityAsync_SamePriorityOnOpenTicket_ReturnsSuccess()
    {
        var options = CreateOptions();
        var ticket = CreateTicket(Status.InProgress, Priority.High);
        await using var context = new SupportDbContext(options);
        await context.Database.EnsureCreatedAsync();
        context.Tickets.Add(ticket);
        await context.SaveChangesAsync();
        var service = new TicketPriorityService(new TicketRepository(context));

        var result = await service.ChangePriorityAsync(
            ticket.Id,
            new ChangeTicketPriorityRequest { Priority = (int)ticket.Priority });

        Assert.True(result.IsSuccessful);
        Assert.Equal(Priority.High, result.Ticket?.Priority);
    }

    private static DbContextOptions<SupportDbContext> CreateOptions() =>
        new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

    private static Ticket CreateTicket(
        Status status = Status.New,
        Priority priority = Priority.Medium) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Priority test ticket",
        Description = "Ticket used for priority service tests.",
        CategoryId = 1,
        Priority = priority,
        Status = status,
        CreatedAt = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero)
    };
}
