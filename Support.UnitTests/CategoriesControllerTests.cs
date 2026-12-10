using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Support.Api.Controllers;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;

namespace Support.UnitTests;

// Перевіряє маршрут, сортування та порожню відповідь ендпоінта категорій.
public sealed class CategoriesControllerTests
{
    [Fact]
    public void GetAll_HasRouteAtApiCategoriesAndGetVerb()
    {
        var route = typeof(CategoriesController).GetCustomAttribute<RouteAttribute>();
        var getAll = typeof(CategoriesController).GetMethod(nameof(CategoriesController.GetAll));

        Assert.Equal("api/categories", route?.Template);
        Assert.NotNull(getAll);
        Assert.NotNull(getAll.GetCustomAttribute<HttpGetAttribute>());

        var success = getAll!
            .GetCustomAttributes(typeof(ProducesResponseTypeAttribute), inherit: false)
            .Cast<ProducesResponseTypeAttribute>()
            .Single();
        Assert.Equal(StatusCodes.Status200OK, success.StatusCode);
        Assert.Equal(typeof(IReadOnlyList<CategoryResponse>), success.Type);
    }

    [Fact]
    public async Task GetAll_CategoriesExist_ReturnsSortedIdNamePairs()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new SupportDbContext(options);
        context.Categories.AddRange(
            new Category { Id = 3, Name = "мережа" },
            new Category { Id = 1, Name = "обладнання" },
            new Category { Id = 2, Name = "доступ" });
        await context.SaveChangesAsync();

        var controller = new CategoriesController(new TicketRepository(context));
        var result = await controller.GetAll(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var categories = Assert.IsAssignableFrom<IReadOnlyList<CategoryResponse>>(ok.Value);
        Assert.Equal([2, 3, 1], categories.Select(category => category.Id));
        Assert.Equal(["доступ", "мережа", "обладнання"], categories.Select(category => category.Name));
        Assert.All(categories, category =>
        {
            Assert.True(category.Id > 0);
            Assert.False(string.IsNullOrWhiteSpace(category.Name));
        });
    }

    [Fact]
    public async Task GetAll_NoCategories_Returns200WithEmptyArray()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new SupportDbContext(options);
        var controller = new CategoriesController(new TicketRepository(context));

        var result = await controller.GetAll(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<CategoryResponse>>(ok.Value));
    }
}
