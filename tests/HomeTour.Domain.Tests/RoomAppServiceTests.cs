using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Common.Paging;
using HomeTour.Application.Rooms;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Queries;
using HomeTour.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

public class RoomAppServiceTests
{
    private class FakeUser(Guid? id) : ICurrentUser
    {
        public Guid? UserId { get; } = id;
        public bool IsAuthenticated => UserId.HasValue;
    }

    private class FixedClock(DateOnly today) : IClock
    {
        public DateTime Now => today.ToDateTime(TimeOnly.MinValue);
        public DateOnly Today => today;
    }

    private readonly Guid _me = Guid.NewGuid();
    private readonly AppDbContext _db;
    private readonly RoomAppService _sut;

    public RoomAppServiceTests()
    {
        var user = new FakeUser(_me);
        _db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, user);
        _sut = new RoomAppService(_db, new PropertyAccessGuard(_db, user), new RoomSignalQuery(_db),
            new FixedClock(new DateOnly(2026, 2, 10)));
    }

    private async Task<Property> AddProperty(string name)
    {
        var p = new Property { OwnerId = _me, Name = name, Address = "x", PaymentDate = 5 };
        _db.Properties.Add(p);
        await _db.SaveChangesAsync();
        return p;
    }

    private async Task<Room> AddRoom(Property p, string name, RoomStatus status = RoomStatus.AVAILABLE)
    {
        var r = new Room { PropertyId = p.Id, Name = name, Status = status, RentAmount = 1_000_000, DefaultPaymentDueDay = 5 };
        _db.Rooms.Add(r);
        await _db.SaveChangesAsync();
        return r;
    }

    private async Task<Contract> AddContract(Room r, ContractStatus status, DateOnly? end = null, string code = "C1",
        DateTime? createdAt = null)
    {
        var c = new Contract
        {
            PropertyId = r.PropertyId, RoomId = r.Id, Code = code, Status = status,
            StartDate = new DateOnly(2026, 1, 1), EndDate = end, PaymentDueDay = 5,
            CreatedAt = createdAt ?? DateTime.UtcNow,
        };
        _db.Contracts.Add(c);
        await _db.SaveChangesAsync();
        return c;
    }

    [Fact]
    public async Task List_sorts_by_property_name_then_room_name_and_carries_actions()
    {
        var b = await AddProperty("Nhà B");
        var a = await AddProperty("Nhà A");
        await AddRoom(b, "Phòng 1");
        await AddRoom(a, "Phòng 2");
        await AddRoom(a, "Phòng 1");

        var page = await _sut.ListAsync(new PagedQuery());

        page.Items.Select(x => $"{x.PropertyName}/{x.Name}")
            .Should().Equal("Nhà A/Phòng 1", "Nhà A/Phòng 2", "Nhà B/Phòng 1");
        // Empty rooms: only the non-urgent CREATE_CONTRACT action.
        page.Items.Should().OnlyContain(x => x.Actions.Count == 1
            && x.Actions[0].Type == RoomActionType.CREATE_CONTRACT && x.PendingTaskCount == 0
            && !x.HasOverdueAlert && x.OverdueAlertMessage == null);
    }

    [Fact]
    public async Task List_with_foreign_property_filter_is_forbidden()
    {
        var other = new Property { OwnerId = Guid.NewGuid(), Name = "Khác", Address = "x", PaymentDate = 5 };
        _db.Properties.Add(other);
        await _db.SaveChangesAsync();
        var q = new PagedQuery();
        q.Filters["propertyId"] = other.Id.ToString();

        await FluentActions.Awaiting(() => _sut.ListAsync(q)).Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task Create_and_update_room()
    {
        var p = await AddProperty("Nhà A");
        var created = await _sut.CreateAsync(new RoomRequest
        {
            PropertyId = p.Id, Name = " Phòng 9 ", RentAmount = 3_000_000, Floor = 2,
        });
        created.Name.Should().Be("Phòng 9");
        created.Status.Should().Be(RoomStatus.AVAILABLE);
        created.DefaultPaymentDueDay.Should().Be(5);

        var updated = await _sut.UpdateAsync(new RoomRequest
        {
            Id = created.Id, Name = "Phòng 10", RentAmount = 3_500_000, DefaultPaymentDueDay = 12,
        });
        updated.Name.Should().Be("Phòng 10");
        updated.RentAmount.Should().Be(3_500_000);
        updated.DefaultPaymentDueDay.Should().Be(12);
    }

    [Fact]
    public async Task Update_allows_manual_status_transition_and_null_keeps_status()
    {
        var p = await AddProperty("Nhà A");
        var r = await AddRoom(p, "Phòng 1");

        var m = await _sut.UpdateAsync(new RoomRequest { Id = r.Id, Name = "Phòng 1", Status = RoomStatus.MAINTENANCE });
        m.Status.Should().Be(RoomStatus.MAINTENANCE);

        var same = await _sut.UpdateAsync(new RoomRequest { Id = r.Id, Name = "Phòng 1" });
        same.Status.Should().Be(RoomStatus.MAINTENANCE);
    }

    [Fact]
    public async Task Update_blocks_status_change_from_occupied()
    {
        var p = await AddProperty("Nhà A");
        var r = await AddRoom(p, "Phòng 1", RoomStatus.OCCUPIED);

        var act = () => _sut.UpdateAsync(new RoomRequest { Id = r.Id, Name = "Phòng 1", Status = RoomStatus.MAINTENANCE });

        (await act.Should().ThrowAsync<BusinessException>()).WithMessage("Không thể đổi trạng thái phòng đang có hợp đồng");
    }

    [Fact]
    public async Task Update_blocks_status_change_to_occupied()
    {
        var p = await AddProperty("Nhà A");
        var r = await AddRoom(p, "Phòng 1");

        var act = () => _sut.UpdateAsync(new RoomRequest { Id = r.Id, Name = "Phòng 1", Status = RoomStatus.OCCUPIED });

        (await act.Should().ThrowAsync<BusinessException>()).WithMessage("Không thể đổi trạng thái phòng đang có hợp đồng");
    }

    [Fact]
    public async Task Delete_removes_room_without_contracts()
    {
        var p = await AddProperty("Nhà A");
        var r = await AddRoom(p, "Phòng 1");

        await _sut.DeleteAsync(r.Id);

        (await _db.Rooms.CountAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData(ContractStatus.ACTIVE)]
    [InlineData(ContractStatus.EXPIRED)]
    [InlineData(ContractStatus.ENDED)]
    [InlineData(ContractStatus.TERMINATED_EARLY)]
    public async Task Delete_is_blocked_by_any_referencing_contract(ContractStatus status)
    {
        var p = await AddProperty("Nhà A");
        var r = await AddRoom(p, "Phòng 1");
        await AddContract(r, status);

        var act = () => _sut.DeleteAsync(r.Id);

        (await act.Should().ThrowAsync<BusinessException>())
            .WithMessage("Phòng còn hợp đồng hoặc hóa đơn chưa xử lý, không thể xóa");
        (await _db.Rooms.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Services_fall_back_to_property_services_when_no_contract()
    {
        var p = await AddProperty("Nhà A");
        var r = await AddRoom(p, "Phòng 1");
        _db.PropertyServices.Add(new PropertyService
        {
            PropertyId = p.Id, ServiceId = Guid.NewGuid(), Name = "Điện", Price = 3500,
            CalculationMethod = ServiceCalculationMethod.PER_UNIT_SIMPLE,
        });
        await _db.SaveChangesAsync();

        var dto = await _sut.GetServicesAsync(r.Id);

        dto.Property.Name.Should().Be("Nhà A");
        dto.Services.Should().ContainSingle().Which.Name.Should().Be("Điện");
    }

    [Fact]
    public async Task Services_use_latest_contract_services_when_contract_exists()
    {
        var p = await AddProperty("Nhà A");
        var r = await AddRoom(p, "Phòng 1");
        _db.PropertyServices.Add(new PropertyService
        {
            PropertyId = p.Id, ServiceId = Guid.NewGuid(), Name = "Điện", Price = 3500,
            CalculationMethod = ServiceCalculationMethod.PER_UNIT_SIMPLE,
        });
        var old = await AddContract(r, ContractStatus.ENDED, code: "C1", createdAt: DateTime.UtcNow.AddDays(-30));
        var latest = await AddContract(r, ContractStatus.ACTIVE, code: "C2");
        _db.ContractServices.AddRange(
            new ContractService { ContractId = old.Id, PropertyId = p.Id, Name = "Cũ", Price = 1 },
            new ContractService { ContractId = latest.Id, PropertyId = p.Id, Name = "Wifi", Price = 100000 },
            new ContractService { ContractId = latest.Id, PropertyId = p.Id, Name = "Tắt", Price = 5, IsEnabled = false });
        await _db.SaveChangesAsync();

        var dto = await _sut.GetServicesAsync(r.Id);

        dto.Services.Should().ContainSingle().Which.Name.Should().Be("Wifi");
    }

    [Fact]
    public async Task Combo_contractable_excludes_open_ended_blocking_and_non_rentable_rooms()
    {
        var p = await AddProperty("Nhà A");
        var free = await AddRoom(p, "Phòng 1");
        var openEnded = await AddRoom(p, "Phòng 2");
        var fixedTerm = await AddRoom(p, "Phòng 3", RoomStatus.OCCUPIED);
        var ended = await AddRoom(p, "Phòng 4");
        var maintenance = await AddRoom(p, "Phòng 5", RoomStatus.MAINTENANCE);
        await AddContract(openEnded, ContractStatus.ACTIVE, null, "C1");
        await AddContract(fixedTerm, ContractStatus.ACTIVE, new DateOnly(2027, 1, 1), "C2");
        await AddContract(ended, ContractStatus.ENDED, null, "C3");

        var combo = await _sut.ComboContractableAsync(p.Id);

        combo.Select(c => c.Label).Should().Equal("Phòng 1", "Phòng 3", "Phòng 4");
        var extra = combo[0].Extra.Should().BeOfType<RoomComboExtra>().Subject;
        extra.PropertyId.Should().Be(p.Id);
        extra.PropertyName.Should().Be("Nhà A");
        extra.RentAmount.Should().Be(1_000_000);
        extra.Status.Should().Be(RoomStatus.AVAILABLE);
        _ = free; _ = maintenance;
    }
}
