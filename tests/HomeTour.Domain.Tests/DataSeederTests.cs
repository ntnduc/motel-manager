using HomeTour.Application.Abstractions;
using HomeTour.Domain.Enums;
using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Persistence.Seed;
using HomeTour.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

public class DataSeederTests
{
    private class FakeUser : ICurrentUser
    {
        public Guid? UserId => null;
        public bool IsAuthenticated => false;
    }

    private static AppDbContext NewDb() => new(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, new FakeUser());

    [Fact]
    public async Task Seed_twice_keeps_same_counts()
    {
        await using var db = NewDb();
        var seeder = new DataSeeder(db, new PasswordHasherAdapter());
        await seeder.SeedAsync();
        var counts = (await db.Services.CountAsync(), await db.CodeConfigs.CountAsync(),
            await db.Provinces.CountAsync(), await db.Districts.CountAsync(), await db.Wards.CountAsync());

        await seeder.SeedAsync();

        (await db.Services.CountAsync()).Should().Be(counts.Item1);
        (await db.CodeConfigs.CountAsync()).Should().Be(counts.Item2);
        (await db.Provinces.CountAsync()).Should().Be(counts.Item3);
        (await db.Districts.CountAsync()).Should().Be(counts.Item4);
        (await db.Wards.CountAsync()).Should().Be(counts.Item5);
    }

    [Fact]
    public async Task Seeds_system_services_with_slugs()
    {
        await using var db = NewDb();
        await new DataSeeder(db, new PasswordHasherAdapter()).SeedAsync();

        var services = await db.Services.ToListAsync();
        services.Select(s => s.NameSlug).Should().BeEquivalentTo("dien", "nuoc", "internet", "rac", "gui-xe");
        services.Should().OnlyContain(s => s.OwnerId == null && s.IsActive && s.CalculationMethod != ServiceCalculationMethod.PER_UNIT_TIERED);
        services.Single(s => s.NameSlug == "dien").CalculationMethod.Should().Be(ServiceCalculationMethod.PER_UNIT_SIMPLE);
    }

    [Fact]
    public async Task Seeds_default_code_configs()
    {
        await using var db = NewDb();
        await new DataSeeder(db, new PasswordHasherAdapter()).SeedAsync();

        var configs = await db.CodeConfigs.ToListAsync();
        configs.Should().HaveCount(2).And.OnlyContain(c => c.PropertyId == null && c.Length == 4 && c.ResetType == CodeResetType.MONTHLY);
        configs.Single(c => c.Code == "CONTRACT").Format.Should().Be("HD{date}{counter}");
        configs.Single(c => c.Code == "INVOICE").Format.Should().Be("HDN{date}{counter}");
    }

    [Fact]
    public async Task Seeds_63_provinces_and_hcm_districts()
    {
        await using var db = NewDb();
        await new DataSeeder(db, new PasswordHasherAdapter()).SeedAsync();

        (await db.Provinces.CountAsync()).Should().Be(63);
        (await db.Districts.CountAsync(d => d.ProvinceCode == "79")).Should().BeGreaterThan(0);
        (await db.Wards.CountAsync()).Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Seeds_demo_user_and_property_idempotently()
    {
        await using var db = NewDb();
        var seeder = new DataSeeder(db, new PasswordHasherAdapter());
        await seeder.SeedAsync();
        await seeder.SeedAsync();

        var user = await db.Users.SingleAsync(u => u.Username == "demo");
        user.IsActive.Should().BeTrue();
        new PasswordHasherAdapter().Verify(user.PasswordHash, "Demo@123").Should().BeTrue();

        var property = await db.Properties.IgnoreQueryFilters().SingleAsync(p => p.OwnerId == user.Id);
        (await db.Rooms.IgnoreQueryFilters().CountAsync(r => r.PropertyId == property.Id)).Should().Be(10);
        var mapped = await db.PropertyServices.IgnoreQueryFilters().Where(ps => ps.PropertyId == property.Id).ToListAsync();
        mapped.Should().HaveCount(await db.Services.CountAsync(s => s.IsDefaultSelected));
        (await db.Wards.AnyAsync(w => w.Code == property.WardCode)).Should().BeTrue();
    }
}
