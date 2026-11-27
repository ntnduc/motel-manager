using HomeTour.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;

namespace HomeTour.Domain.Tests;

public class MigrationSnapshotTests
{
    [Fact]
    public void Model_matches_migration_snapshot()
    {
        // Npgsql provider with a dummy connection string; nothing connects.
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=unused")
            .UseSnakeCaseNamingConvention()
            .Options;
        using var db = new AppDbContext(options);
        var sp = ((IInfrastructure<IServiceProvider>)db).Instance;

        var snapshotModel = sp.GetRequiredService<IMigrationsAssembly>().ModelSnapshot?.Model;
        snapshotModel.Should().NotBeNull();
        var finalSnapshot = sp.GetRequiredService<IModelRuntimeInitializer>().Initialize(snapshotModel!);
        var designModel = sp.GetRequiredService<IDesignTimeModel>().Model;

        var ops = sp.GetRequiredService<IMigrationsModelDiffer>()
            .GetDifferences(finalSnapshot.GetRelationalModel(), designModel.GetRelationalModel());
        ops.Should().BeEmpty("the model must match the latest migration snapshot");
    }
}
