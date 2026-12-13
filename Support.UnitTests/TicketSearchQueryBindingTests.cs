using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Support.Api.Controllers;
using Support.Api.Data;
using Support.Api.DTOs;
using Support.Api.Models;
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

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"priority\":4}")]
    public async Task ChangePriority_MissingOrInvalidPriority_Returns400(string requestBody)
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
                    services.AddSingleton(CreateUnused<ITicketPriorityService>());
                })
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapControllers());
                }))
            .StartAsync();
        using var client = host.GetTestClient();
        using var content = new StringContent(requestBody, System.Text.Encoding.UTF8, "application/json");

        var response = await client.PatchAsync($"/api/tickets/{Guid.NewGuid()}/priority", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Search_OnlyUnassignedBindsQueryAndRejectsConflictingAssignee()
    {
        var repository = DispatchProxy.Create<ITicketRepository, SearchRepositoryProxy>();
        var repositoryProxy = (SearchRepositoryProxy)(object)repository;
        using var host = await new HostBuilder()
            .ConfigureWebHost(webHost => webHost
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddControllers()
                        .AddApplicationPart(typeof(TicketsController).Assembly);
                    services.AddSingleton(CreateUnused<ITicketCreationService>());
                    services.AddSingleton(repository);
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

        var filteredResponse = await client.GetAsync("/api/tickets?OnlyUnassigned=true&Status=0");
        var conflictResponse = await client.GetAsync("/api/tickets?OnlyUnassigned=true&AssigneeId=2");
        var conflictBody = await conflictResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, filteredResponse.StatusCode);
        Assert.True(repositoryProxy.SearchRequest?.OnlyUnassigned);
        Assert.Equal(Support.Api.Models.Status.New, repositoryProxy.SearchRequest?.Status);
        Assert.Equal(1, repositoryProxy.SearchCalls);
        Assert.Equal(HttpStatusCode.BadRequest, conflictResponse.StatusCode);
        Assert.Contains("OnlyUnassigned=true", conflictBody);
        Assert.Contains("AssigneeId", conflictBody);
        Assert.Equal(1, repositoryProxy.SearchCalls);
    }

    private static T CreateUnused<T>() where T : class => DispatchProxy.Create<T, UnusedServiceProxy>();

    public class SearchRepositoryProxy : DispatchProxy
    {
        public TicketSearchRequest? SearchRequest { get; private set; }

        public int SearchCalls { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != nameof(ITicketRepository.SearchAsync))
            {
                throw new InvalidOperationException("Only ticket search is expected in this test.");
            }

            SearchRequest = (TicketSearchRequest)args![0]!;
            SearchCalls++;
            return Task.FromResult<IReadOnlyList<Ticket>>([]);
        }
    }

    public class UnusedServiceProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            throw new InvalidOperationException("The service should not be called for invalid query input.");
        }
    }
}
