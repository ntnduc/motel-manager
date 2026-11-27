using FluentValidation;
using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Common.Paging;
using HomeTour.Application.Properties;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

public class PropertyAppServiceTests
{
    private class FakeUser(Guid? id) : ICurrentUser
    {
        public Guid? UserId { get; } = id;
        public bool IsAuthenticated => UserId.HasValue;
    }

    private readonly Guid _me = Guid.NewGuid();
    private readonly AppDbContext _db;
    private readonly PropertyAppService _sut;

    public PropertyAppServiceTests()
    {
        var user = new FakeUser(_me);
        _db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, user);
        _sut = new PropertyAppService(_db, user, new PropertyServiceManager(_db, user));
    }

    private static PropertyServiceItem Svc(string name, decimal price, Guid? id = null) => new()
    {
        Id = id, IsNew = id is null, Name = name, Price = price,
        CalculationMethod = ServiceCalculationMethod.FIXED_PER_ROOM,
    };

    private static PropertyRequest Request(int rooms = 5, int? floors = 2, params PropertyServiceItem[] services) => new()
    {
        Name = "Nhà A", Address = "12 Lê Lợi", ProvinceCode = "01", DistrictCode = "001", WardCode = "00001",
        DefaultRoomRent = 2_000_000, NumberFloor = floors, TotalRoom = rooms, PaymentDate = 10,
        Services = services.ToList(),
    };

    [Fact]
    public async Task Create_saves_property_services_and_rooms()
    {
        var dto = await _sut.CreateAsync(Request(5, 2, Svc("Điện", 3500), Svc("Wifi", 100000)));

        dto.Services.Should().HaveCount(2);
        var p = await _db.Properties.SingleAsync();
        p.OwnerId.Should().Be(_me);
        p.PaymentDate.Should().Be(10);
        var rooms = await _db.Rooms.OrderBy(r => r.Name).ToListAsync();
        rooms.Should().HaveCount(5);
        rooms.Count(r => r.Floor == 1).Should().Be(3);
        rooms.Should().OnlyContain(r => r.PropertyId == p.Id && r.DefaultPaymentDueDay == 10 && r.RentAmount == 2_000_000);
        dto.StatusRooms.Should().Be(PropertyRoomsStatus.PARTIAL);
    }

    [Fact]
    public async Task Update_removes_services_and_changes_fields()
    {
        var created = await _sut.CreateAsync(Request(2, null, Svc("Điện", 3500), Svc("Wifi", 100000)));
        var wifi = created.Services.Single(s => s.Name == "Wifi");
        var dien = created.Services.Single(s => s.Name == "Điện");

        var req = Request(2, null, Svc("Điện mới", 4000, dien.Id));
        req.Id = created.Id;
        req.Name = "Nhà B";
        req.RemoveServiceIds = [wifi.Id];
        var updated = await _sut.UpdateAsync(req);

        updated.Name.Should().Be("Nhà B");
        updated.Services.Should().ContainSingle().Which.Name.Should().Be("Điện mới");
    }

    [Fact]
    public async Task Get_of_foreign_property_is_not_found()
    {
        var foreign = new Property { OwnerId = Guid.NewGuid(), Name = "X", Address = "Y" };
        _db.Properties.Add(foreign);
        await _db.SaveChangesAsync();

        var act = () => _sut.GetAsync(foreign.Id);
        (await act.Should().ThrowAsync<NotFoundException>()).Which.Message.Should().Be("Không tìm thấy dữ liệu!");
    }

    [Fact]
    public async Task List_returns_full_address_and_rooms_status()
    {
        _db.Provinces.Add(new Province { Code = "01", Name = "Hà Nội", FullName = "Thành phố Hà Nội" });
        _db.Districts.Add(new District { Code = "001", Name = "Ba Đình", FullName = "Quận Ba Đình", ProvinceCode = "01" });
        _db.Wards.Add(new Ward { Code = "00001", Name = "Phúc Xá", FullName = "Phường Phúc Xá", DistrictCode = "001" });
        await _db.SaveChangesAsync();

        var empty = Request(0, null);
        empty.Name = "Rỗng";
        await _sut.CreateAsync(empty);
        var full = await _sut.CreateAsync(Request(2, null));
        foreach (var r in await _db.Rooms.Where(r => r.PropertyId == full.Id).ToListAsync())
            r.Status = RoomStatus.OCCUPIED;
        await _db.SaveChangesAsync();

        var page = await _sut.ListAsync(new PagedQuery());

        page.Total.Should().Be(2);
        var f = page.Items.Single(x => x.Id == full.Id);
        f.FullAddress.Should().Be("12 Lê Lợi - Phường Phúc Xá - Quận Ba Đình - Thành phố Hà Nội");
        f.StatusRooms.Should().Be(PropertyRoomsStatus.FULL);
        page.Items.Single(x => x.Name == "Rỗng").StatusRooms.Should().Be(PropertyRoomsStatus.EMPTY);

        var combo = await _sut.ComboAsync();
        combo.Should().HaveCount(2);
        combo[0].Label.Should().Be("Nhà A".CompareTo("Rỗng") < 0 ? "Nhà A" : "Rỗng");
    }

    [Fact]
    public async Task Delete_is_blocked_by_active_contract_or_unpaid_invoice()
    {
        var created = await _sut.CreateAsync(Request(1, null));
        var room = await _db.Rooms.SingleAsync();
        _db.Contracts.Add(new Contract { PropertyId = created.Id, RoomId = room.Id, Status = ContractStatus.ACTIVE, Code = "C1" });
        await _db.SaveChangesAsync();

        var act = () => _sut.DeleteAsync(created.Id);
        (await act.Should().ThrowAsync<BusinessException>()).Which.Message
            .Should().Be("Tài sản còn hợp đồng hoặc hóa đơn chưa xử lý, không thể xóa");
    }

    [Fact]
    public async Task Delete_removes_property_rooms_and_services()
    {
        var created = await _sut.CreateAsync(Request(3, null, Svc("Điện", 1)));

        await _sut.DeleteAsync(created.Id);

        (await _db.Properties.CountAsync()).Should().Be(0);
        (await _db.Rooms.IgnoreQueryFilters().CountAsync()).Should().Be(0);
        (await _db.PropertyServices.CountAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData(5.5, "Ngày thanh toán phải là số nguyên!")]
    [InlineData(0, "Ngày thanh toán không hợp lệ!")]
    [InlineData(32, "Ngày thanh toán không hợp lệ!")]
    public void PaymentDate_validation_messages(double value, string message)
    {
        var req = Request();
        req.PaymentDate = (decimal)value;

        var result = new PropertyRequestValidator().Validate(req);

        result.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be(message);
    }

    [Fact]
    public void Valid_request_and_service_items_validate()
    {
        var validator = new PropertyRequestValidator();
        validator.Validate(Request(3, 1, Svc("Điện", 0))).IsValid.Should().BeTrue();

        var bad = Request(3, 1, Svc("", -1));
        validator.Validate(bad).Errors.Should().HaveCount(2);
    }
}
