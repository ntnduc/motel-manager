using HomeTour.Application.Abstractions;
using HomeTour.Infrastructure.Time;
using Microsoft.Extensions.DependencyInjection;

namespace HomeTour.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IClock, SystemClock>();
        return services;
    }
}
