using FluentValidation;
using HomeTour.Application.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace HomeTour.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddScoped<IAuthService, AuthService>();
        return services;
    }
}
