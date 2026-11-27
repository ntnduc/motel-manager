using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Properties;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

public class PropertyServiceManagerTests
{
    private class FakeUser(Guid? id) : ICurrentUser
    {
        public Guid? UserId { get; } = id;
        public bool IsAuthenticated => UserId.HasValue;
    }

    private readonly AppDbContext _db = new(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly Guid _me = Guid.NewGuid();
    private readonly Guid _propertyId = Guid.NewGuid();

    private PropertyServiceManager Sut() => new(_db, new FakeUser(_me));

    private static PropertyServiceItem Item(string name, decimal price, Guid? id = null, bool isNew = false,
        Guid? serviceId = null) => new()
    {
        Id = id, IsNew = isNew, ServiceId = serviceId, Name = name, Price = price,
        CalculationMethod = ServiceCalculationMethod.FIXED_PER_ROOM,
    };

    [Fact]
    public async Task Existing_item_updates_mapping()
    {
        var svc = new Service { Name = "Điện", NameSlug = "dien" };
        var ps = new PropertyService { PropertyId = _propertyId, Service = svc, Name = "Điện", Price = 1 };
        _db.PropertyServices.Add(ps);
        await _db.SaveChangesAsync();

        await Sut().CreateOrUpdateAsync([Item("Điện mới", 3500, id: ps.Id)], _propertyId, null);
        await _db.SaveChangesAsync();

        var row = await _db.PropertyServices.SingleAsync();
        row.Name.Should().Be("Điện mới");
        row.Price.Should().Be(3500);
    }

    [Fact]
    public async Task New_with_serviceId_upserts_mapping()
    {
        var svc = new Service { Name = "Nước", NameSlug = "nuoc" };
        _db.Services.Add(svc);
        await _db.SaveChangesAsync();

        await Sut().CreateOrUpdateAsync([Item("Nước", 100, isNew: true, serviceId: svc.Id)], _propertyId, null);
        await _db.SaveChangesAsync();
        await Sut().CreateOrUpdateAsync([Item("Nước", 200, isNew: true, serviceId: svc.Id)], _propertyId, null);
        await _db.SaveChangesAsync();

        var row = await _db.PropertyServices.SingleAsync();
        row.Price.Should().Be(200);
    }

    [Fact]
    public async Task New_without_serviceId_creates_custom_service_and_mapping()
    {
        await Sut().CreateOrUpdateAsync([Item("Giặt ủi", 50, isNew: true)], _propertyId, null);
        await _db.SaveChangesAsync();

        var service = await _db.Services.SingleAsync();
        service.OwnerId.Should().Be(_me);
        service.IsDefaultSelected.Should().BeFalse();
        service.NameSlug.Should().NotBeEmpty();
        var row = await _db.PropertyServices.SingleAsync();
        row.ServiceId.Should().Be(service.Id);
        row.PropertyId.Should().Be(_propertyId);
    }

    [Fact]
    public async Task RemoveIds_deletes_mappings()
    {
        var svc = new Service { Name = "Rác", NameSlug = "rac" };
        var ps = new PropertyService { PropertyId = _propertyId, Service = svc, Name = "Rác" };
        _db.PropertyServices.Add(ps);
        await _db.SaveChangesAsync();

        await Sut().CreateOrUpdateAsync([], _propertyId, [ps.Id]);
        await _db.SaveChangesAsync();

        (await _db.PropertyServices.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Cannot_map_another_owners_custom_service()
    {
        var svc = new Service { Name = "Bảo vệ", NameSlug = "bao ve", OwnerId = Guid.NewGuid() };
        _db.Services.Add(svc);
        await _db.SaveChangesAsync();

        var act = () => Sut().CreateOrUpdateAsync([Item("x", 1, isNew: true, serviceId: svc.Id)], _propertyId, null);

        await act.Should().ThrowAsync<NotFoundException>().WithMessage("Không tìm thấy dữ liệu!");
    }
}
