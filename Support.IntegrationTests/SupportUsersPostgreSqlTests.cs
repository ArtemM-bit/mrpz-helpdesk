using Microsoft.EntityFrameworkCore;
using Support.Api.Data;
using Support.Api.Models;

namespace Support.IntegrationTests;

[Collection("PostgreSQL integration tests")]
public sealed class SupportUsersPostgreSqlTests
{
    [Fact]
    public async Task GetSupportEmployees_FiltersAndSortsInPostgreSql()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync();
        var repeatedTestUsers = await database.Context.Users
            .Where(user => user.Id >= 100 && user.Id <= 103)
            .ToListAsync();
        database.Context.Users.RemoveRange(repeatedTestUsers);
        await database.Context.SaveChangesAsync();

        var seedSupportUser = await database.Context.Users.FindAsync(2);
        if (seedSupportUser is not null)
        {
            seedSupportUser.IsSupportEmployee = true;
        }

        database.Context.Users.AddRange(
            new User { Id = 100, FullName = "Яна Сидоренко", IsSupportEmployee = true },
            new User { Id = 101, FullName = "Олена Коваленко", IsSupportEmployee = false },
            new User { Id = 102, FullName = "Іван Петренко", IsSupportEmployee = true },
            new User { Id = 103, FullName = "Богдан Мельник", IsSupportEmployee = true });
        await database.Context.SaveChangesAsync();

        var employees = await new TicketRepository(database.Context).GetSupportEmployeesAsync();

        Assert.Equal([103, 2, 102, 100], employees.Select(employee => employee.Id));
        Assert.Equal(["Богдан Мельник", "Іван Петренко", "Іван Петренко", "Яна Сидоренко"],
            employees.Select(employee => employee.FullName));
        Assert.All(employees, employee =>
        {
            Assert.True(employee.Id > 0);
            Assert.False(string.IsNullOrWhiteSpace(employee.FullName));
        });
    }

    [Fact]
    public async Task GetSupportEmployees_NoSupportEmployees_ReturnsEmptyArray()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync();

        foreach (var user in await database.Context.Users.ToListAsync())
        {
            user.IsSupportEmployee = false;
        }
        await database.Context.SaveChangesAsync();

        var employees = await new TicketRepository(database.Context).GetSupportEmployeesAsync();

        Assert.Empty(employees);
    }
}
