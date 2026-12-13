using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Support.Api.Controllers;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;

namespace Support.UnitTests;

// Перевіряє маршрут, фільтрацію, сортування та порожню відповідь працівників підтримки.
public sealed class UsersControllerTests
{
    [Fact]
    public void GetSupportEmployees_HasRouteAtApiUsersSupportAndGetVerb()
    {
        var route = typeof(UsersController).GetCustomAttribute<RouteAttribute>();
        var getSupportEmployees = typeof(UsersController).GetMethod(
            nameof(UsersController.GetSupportEmployees));

        Assert.Equal("api/users", route?.Template);
        Assert.NotNull(getSupportEmployees);
        Assert.Equal("support", getSupportEmployees.GetCustomAttribute<HttpGetAttribute>()?.Template);

        var success = getSupportEmployees!
            .GetCustomAttributes(typeof(ProducesResponseTypeAttribute), inherit: false)
            .Cast<ProducesResponseTypeAttribute>()
            .Single();
        Assert.Equal(StatusCodes.Status200OK, success.StatusCode);
        Assert.Equal(typeof(IReadOnlyList<SupportUserResponse>), success.Type);
    }

    [Fact]
    public async Task GetSupportEmployees_FiltersAndSortsSupportEmployees()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new SupportDbContext(options);
        context.Users.AddRange(
            new User { Id = 10, FullName = "Яна Сидоренко", IsSupportEmployee = true },
            new User { Id = 11, FullName = "Олена Коваленко", IsSupportEmployee = false },
            new User { Id = 12, FullName = "Іван Петренко", IsSupportEmployee = true });
        await context.SaveChangesAsync();

        var controller = new UsersController(new TicketRepository(context));
        var result = await controller.GetSupportEmployees(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var employees = Assert.IsAssignableFrom<IReadOnlyList<SupportUserResponse>>(ok.Value);
        Assert.Equal([12, 10], employees.Select(employee => employee.Id));
        Assert.Equal(["Іван Петренко", "Яна Сидоренко"], employees.Select(employee => employee.FullName));
    }

    [Fact]
    public async Task GetSupportEmployees_NoSupportEmployees_Returns200WithEmptyArray()
    {
        var options = new DbContextOptionsBuilder<SupportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new SupportDbContext(options);
        var controller = new UsersController(new TicketRepository(context));

        var result = await controller.GetSupportEmployees(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<SupportUserResponse>>(ok.Value));
    }
}
