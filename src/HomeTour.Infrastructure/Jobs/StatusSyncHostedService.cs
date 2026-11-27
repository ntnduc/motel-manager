using Cronos;
using HomeTour.Application.Abstractions;
using HomeTour.Application.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HomeTour.Infrastructure.Jobs;

/// <summary>Runs the status sync for all owners once at startup, then daily at 00:05 Asia/Ho_Chi_Minh (spec 8.4).</summary>
public sealed class StatusSyncHostedService(
    IServiceScopeFactory scopeFactory,
    IClock clock,
    ILogger<StatusSyncHostedService> log) : BackgroundService
{
    private static readonly CronExpression Cron = CronExpression.Parse("5 0 * * *");
    private static readonly TimeZoneInfo VnZone = ResolveZone();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await RunOnceAsync(stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                var next = Cron.GetNextOccurrence(DateTime.UtcNow, VnZone);
                if (next is null) break;
                var delay = next.Value - DateTime.UtcNow;
                if (delay > TimeSpan.Zero) await Task.Delay(delay, stoppingToken);
                await RunOnceAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host is shutting down.
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Status sync scheduler stopped unexpectedly");
        }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IStatusSyncService>();
            var result = await service.RunAsync(null, clock.Today, ct);
            log.LogInformation("Status sync finished: {@Result}", result);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Status sync run failed");
        }
    }

    private static TimeZoneInfo ResolveZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"); }
    }
}
