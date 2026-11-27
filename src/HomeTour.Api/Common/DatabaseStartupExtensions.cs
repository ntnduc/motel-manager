using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace HomeTour.Api.Common;

public static class DatabaseStartupExtensions
{
    /// <summary>Applies pending migrations and seeds reference data. Fails fast on error.</summary>
    public static async Task MigrateAndSeedAsync(this WebApplication app, CancellationToken ct = default)
    {
        try
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.MigrateAsync(ct);
            await scope.ServiceProvider.GetRequiredService<DataSeeder>().SeedAsync(ct);
            Log.Information("Database migrated and seeded");
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Database migration/seed failed. Is Postgres running? Try: docker compose up -d");
            throw;
        }
    }
}
