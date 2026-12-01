using Microsoft.EntityFrameworkCore;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;
using Support.Api.Services;

namespace Support.UnitTests;

// Перевіряє нормалізацію даних заявки, обмеження полів і відмову від збереження при помилках.
public sealed class CreateTicketRequestValidatorTests
{
    // Граничні довжини 150 і 4000 символів мають пройти перевірку.
    [Fact]
    public async Task ValidateAsync_AcceptsMaximumLengths()
    {
        await using var context = await CreateContextWithCategoryAsync();
        var validator = new CreateTicketRequestValidator(context);
        var request = ValidRequest() with
        {
            Title = $" {new string('t', 150)} ",
            Description = $" {new string('d', 4000)} "
        };

        var result = await validator.ValidateAsync(request);

        Assert.True(result.IsValid);
        Assert.Equal(new string('t', 150), result.NormalizedRequest!.Title);
        Assert.Equal(new string('d', 4000), result.NormalizedRequest.Description);
    }

    // Один символ після обрізання пробілів — мінімальне допустиме значення.
    [Fact]
    public async Task ValidateAsync_AcceptsOneCharacterAfterTrimming()
    {
        await using var context = await CreateContextWithCategoryAsync();
        var validator = new CreateTicketRequestValidator(context);
        var request = ValidRequest() with { Title = " x ", Description = " y " };

        var result = await validator.ValidateAsync(request);

        Assert.True(result.IsValid);
        Assert.Equal("x", result.NormalizedRequest!.Title);
        Assert.Equal("y", result.NormalizedRequest.Description);
    }

    // Сервіс отримує заголовок та опис без пробілів по краях.
    [Fact]
    public async Task ValidateAsync_TrimsTitleAndDescription()
    {
        await using var context = await CreateContextWithCategoryAsync();
        var validator = new CreateTicketRequestValidator(context);
        var request = ValidRequest() with { Title = "  title  ", Description = "  description  " };

        var result = await validator.ValidateAsync(request);

        Assert.True(result.IsValid);
        Assert.Equal("title", result.NormalizedRequest!.Title);
        Assert.Equal("description", result.NormalizedRequest.Description);
    }

    // Null, порожній і пробільний заголовки дають помилку поля Title.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ValidateAsync_RejectsMissingTitle(string? title)
    {
        await using var context = await CreateContextWithCategoryAsync();
        var validator = new CreateTicketRequestValidator(context);
        var request = ValidRequest() with { Title = title! };

        var result = await validator.ValidateAsync(request);

        Assert.False(result.IsValid);
        Assert.Contains(nameof(CreateTicketRequest.Title), result.Errors.Keys);
    }

    // Заголовок понад 150 символів дає помилку поля Title.
    [Fact]
    public async Task ValidateAsync_RejectsTitleLongerThan150Characters()
    {
        await using var context = await CreateContextWithCategoryAsync();
        var validator = new CreateTicketRequestValidator(context);
        var request = ValidRequest() with { Title = new string('t', 151) };

        var result = await validator.ValidateAsync(request);

        Assert.False(result.IsValid);
        Assert.Contains(nameof(CreateTicketRequest.Title), result.Errors.Keys);
    }

    // Null, порожній і пробільний описи дають помилку поля Description.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ValidateAsync_RejectsMissingDescription(string? description)
    {
        await using var context = await CreateContextWithCategoryAsync();
        var validator = new CreateTicketRequestValidator(context);
        var request = ValidRequest() with { Description = description! };

        var result = await validator.ValidateAsync(request);

        Assert.False(result.IsValid);
        Assert.Contains(nameof(CreateTicketRequest.Description), result.Errors.Keys);
    }

    // Опис понад 4000 символів дає помилку поля Description.
    [Fact]
    public async Task ValidateAsync_RejectsDescriptionLongerThan4000Characters()
    {
        await using var context = await CreateContextWithCategoryAsync();
        var validator = new CreateTicketRequestValidator(context);
        var request = ValidRequest() with { Description = new string('d', 4001) };

        var result = await validator.ValidateAsync(request);

        Assert.False(result.IsValid);
        Assert.Contains(nameof(CreateTicketRequest.Description), result.Errors.Keys);
    }

    // Невідома категорія й невідомий пріоритет мають дати дві окремі помилки.
    [Fact]
    public async Task ValidateAsync_RejectsUnknownCategoryAndPriority()
    {
        await using var context = await CreateContextWithCategoryAsync();
        var validator = new CreateTicketRequestValidator(context);
        var request = ValidRequest() with { CategoryId = 999, Priority = (Priority)999 };

        var result = await validator.ValidateAsync(request);

        Assert.False(result.IsValid);
        Assert.Contains(nameof(CreateTicketRequest.CategoryId), result.Errors.Keys);
        Assert.Contains(nameof(CreateTicketRequest.Priority), result.Errors.Keys);
        Assert.All(result.Errors.Values.SelectMany(messages => messages), message =>
            Assert.False(string.IsNullOrWhiteSpace(message)));
    }

    // Запит із помилками не створює запису в базі.
    [Fact]
    public async Task ValidateAsync_DoesNotAddTicketWhenRequestIsInvalid()
    {
        await using var context = await CreateContextWithCategoryAsync();
        var validator = new CreateTicketRequestValidator(context);
        var request = ValidRequest() with { Title = " " };

        await validator.ValidateAsync(request);

        Assert.Empty(await context.Tickets.ToListAsync());
    }

    // Базовий валідний запит для тестів, які змінюють одне або декілька полів.
    private static CreateTicketRequest ValidRequest() => new()
    {
        Title = "Title",
        Description = "Description",
        CategoryId = 1,
        Priority = Priority.Medium
    };

    // Готує ізольований контекст InMemory із категорією для валідних запитів.
    private static async Task<SupportDbContext> CreateContextWithCategoryAsync()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var context = new SupportDbContext(options);
        await context.Database.EnsureCreatedAsync();
        return context;
    }
}
