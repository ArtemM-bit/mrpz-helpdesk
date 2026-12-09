using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Support.Api.Controllers;
using Support.Api.Data;
using Support.Api.Services;

namespace Support.UnitTests;

public sealed class TicketSearchQueryBindingTests
{
    [Fact]
    public async Task Search_NonNumericLimit_Returns400()
    {
        using var host = await new HostBuilder()
            .ConfigureWebHost(webHost => webHost
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddControllers()
                        .AddApplicationPart(typeof(TicketsController).Assembly);
                    services.AddSingleton(CreateUnused<ITicketCreationService>());
                    services.AddSingleton(CreateUnused<ITicketRepository>());
                    services.AddSingleton(CreateUnused<ITicketAssignmentService>());
                    services.AddSingleton(CreateUnused<ITicketStatusService>());
                    services.AddSingleton(CreateUnused<ITicketCommentService>());
                    services.AddSingleton(CreateUnused<ITicketDeadlineService>());
                })
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapControllers());
                }))
            .StartAsync();
        using var client = host.GetTestClient();

        var response = await client.GetAsync("/api/tickets?limit=abc");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static T CreateUnused<T>() where T : class => DispatchProxy.Create<T, UnusedServiceProxy>();

    public class UnusedServiceProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            throw new InvalidOperationException("The service should not be called for invalid query input.");
        }
    }
}
