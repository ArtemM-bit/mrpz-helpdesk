using Microsoft.Extensions.DependencyInjection;
using Support.Api.Data;

namespace Support.Api.Services;

// Зосереджує реєстрацію залежностей прикладної частини API.
public static class ServiceCollectionExtensions
{
    // Підключає реалізації сервісів і репозиторію для контролерів та інших споживачів. За допомогою Dependency injection контейнер створює екземпляри сервісів і передає їх у конструктори контролерів.
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        // Годинник спільний для застосунку. Сервіси з AddScoped створюються один раз на область запиту.
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<ICurrentUserContext, HttpCurrentUserContext>();
        services.AddScoped<IStatusService, StatusService>();
        services.AddScoped<ITicketRepository, TicketRepository>();
        services.AddScoped<CreateTicketRequestValidator>();
        // Коли контролер запитує ITicketCreationService, контейнер передає йому TicketCreationService.
        services.AddScoped<ITicketCreationService, TicketCreationService>();
        services.AddScoped<ITicketAssignmentService, TicketAssignmentService>();
        services.AddScoped<ITicketDeadlineService, TicketDeadlineService>();
        services.AddScoped<ITicketStatusService, TicketStatusService>();
        services.AddScoped<ITicketPriorityService, TicketPriorityService>();
        services.AddScoped<ITicketCommentService, TicketCommentService>();

        return services;
    }
}
