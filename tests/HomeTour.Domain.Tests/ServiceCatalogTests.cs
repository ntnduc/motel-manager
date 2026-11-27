using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Paging;
using HomeTour.Application.Services;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using HomeTour.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

public class ServiceCatalogTests
{
    private class FakeUser(Guid? id) : ICurrentUser
    {
        public Guid? UserId { get; } = id;
        public bool IsAuthenticated => UserId.HasValue;
    }

    private readonly AppDbContext _db = new(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly Guid _me = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();

    private static Service Svc(string name, Guid? owner = null, bool active = true, bool sel = false) => new()
    {
        Name = name, NameSlug = Slug.From(name), OwnerId = owner, IsActive = active, IsDefaultSelected = sel,
        CalculationMethod = ServiceCalculationMethod.FIXED_PER_ROOM,
    };

    private async Task<ServiceCatalogService> SeedAsync()
    {
        _db.Services.AddRange(
            Svc("Điện", sel: true), Svc("Nước", sel: true), Svc("Rác", active: false),
            Svc("Giặt ủi", _me), Svc("Bảo vệ", _other));
        await _db.SaveChangesAsync();
        return new ServiceCatalogService(_db, new FakeUser(_me));
    }

    [Fact]
    public async Task List_returns_active_system_and_own_services_only()
    {
        var res = await (await SeedAsync()).ListAsync(new PagedQuery());

        res.Items.Select(i => i.Name).Should().BeEquivalentTo("Điện", "Nước", "Giặt ủi");
        res.Total.Should().Be(3);
    }

    [Fact]
    public async Task GlobalKey_is_accent_insensitive()
    {
        var svc = await SeedAsync();
        var q = new PagedQuery { GlobalKey = "dien" };

        (await svc.ListAsync(q)).Items.Should().ContainSingle(i => i.Name == "Điện");

        q.GlobalKey = "giat u";
        (await svc.ListAsync(q)).Items.Should().ContainSingle(i => i.Name == "Giặt ủi");
    }

    [Fact]
    public async Task DefaultSelected_returns_active_system_defaults()
    {
        var items = await (await SeedAsync()).GetDefaultSelectedAsync();

        items.Select(i => i.Name).Should().BeEquivalentTo("Điện", "Nước");
    }
}
