using HomeTour.Application.Abstractions;
using HomeTour.Application.Rooms;
using HomeTour.Infrastructure.Codes;
using HomeTour.Infrastructure.Files;
using HomeTour.Infrastructure.Jobs;
using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Persistence.Interceptors;
using HomeTour.Infrastructure.Persistence.Seed;
using HomeTour.Infrastructure.Queries;
using HomeTour.Infrastructure.Security;
using HomeTour.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HomeTour.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IClock, SystemClock>();
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IPasswordHasher, PasswordHasherAdapter>();
        services.AddScoped<AuditInterceptor>();
        services.AddScoped<IPropertyAccessGuard, PropertyAccessGuard>();
        services.AddScoped<ICodeGenerator, CodeGenerator>();
        services.AddScoped<DataSeeder>();
        services.AddScoped<IRoomSignalQuery, RoomSignalQuery>();
        services.Configure<FileStorageOptions>(configuration.GetSection(FileStorageOptions.SectionName));
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddDbContext<AppDbContext>((sp, options) => options
            .UseNpgsql(configuration.GetConnectionString("Default"))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));
        // Daily status job; can be turned off with Jobs:StatusSync:Enabled=false (tests, extra instances).
        if (configuration.GetValue("Jobs:StatusSync:Enabled", true))
        {
            services.AddHostedService<StatusSyncHostedService>();
        }
        return services;
    }
}
