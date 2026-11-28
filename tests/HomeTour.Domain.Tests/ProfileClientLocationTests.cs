using HomeTour.Application.Abstractions;
using HomeTour.Application.Clients;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Common.Paging;
using HomeTour.Application.Files;
using HomeTour.Application.Locations;
using HomeTour.Application.Profile;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HomeTour.Domain.Tests;

public class ProfileClientLocationTests
{
    private class FakeUser(Guid? id) : ICurrentUser
    {
        public Guid? UserId { get; } = id;
        public bool IsAuthenticated => UserId.HasValue;
    }

    private class FixedClock : IClock
    {
        public DateTime Now => new(2026, 2, 10, 8, 0, 0, DateTimeKind.Utc);
        public DateOnly Today => new(2026, 2, 10);
    }

    private readonly Guid _me = Guid.NewGuid();
    private readonly string _dbName = Guid.NewGuid().ToString();
    private readonly AppDbContext _db;

    public ProfileClientLocationTests()
    {
        _db = NewDb(_me);
        _db.Users.Add(new User { Id = _me, Username = "demo", PasswordHash = "x", FullName = "Demo" });
        _db.Users.Add(new User
        {
            Id = Guid.NewGuid(), Username = "other", PasswordHash = "x", FullName = "Other",
            Email = "taken@x.vn", Phone = "+84911111111",
        });
        _db.SaveChanges();
    }

    private AppDbContext NewDb(Guid? user) => new(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_dbName).Options, new FakeUser(user));

    private ProfileService Profile()
    {
        var user = new FakeUser(_me);
        var files = new FileService(_db, new FileServiceTests.MemoryStorage(), user,
            new PropertyAccessGuard(_db, user), new FixedClock());
        return new ProfileService(_db, user, files, NullLogger<ProfileService>.Instance);
    }

    private ClientService Clients(AppDbContext? db = null, Guid? user = null) =>
        new(db ?? _db, new FakeUser(user ?? _me));

    private static FileUpload Png() => new("me.png", "image/png", 10, () => new MemoryStream(new byte[10]));

    // ---- Profile ----

    [Fact]
    public async Task Update_profile_lowercases_email_and_normalizes_phone()
    {
        var dto = await Profile().UpdateAsync(new UpdateProfileRequest(" Nguyễn Văn A ", " Me@Mail.VN ", "0912 345 678"));

        dto.FullName.Should().Be("Nguyễn Văn A");
        dto.Email.Should().Be("me@mail.vn");
        dto.Phone.Should().Be("+84912345678");
    }

    [Fact]
    public async Task Update_profile_with_taken_email_or_phone_is_conflict()
    {
        var email = () => Profile().UpdateAsync(new UpdateProfileRequest("A", "TAKEN@x.vn", null));
        var phone = () => Profile().UpdateAsync(new UpdateProfileRequest("A", null, "0911111111"));

        (await email.Should().ThrowAsync<ConflictException>()).Which.Message.Should().Be("Email đã được sử dụng!");
        (await phone.Should().ThrowAsync<ConflictException>()).Which.Message
            .Should().Be("Số điện thoại đã được sử dụng!");
    }

    [Fact]
    public async Task Avatar_upload_replaces_and_soft_deletes_previous_then_remove_clears_it()
    {
        var first = await Profile().UploadAvatarAsync(Png());
        var second = await Profile().UploadAvatarAsync(Png());

        second.AvatarFileId.Should().NotBe(first.AvatarFileId!.Value);
        second.AvatarUrl.Should().Be($"/api/files/{second.AvatarFileId}");
        var old = await _db.FileEntries.IgnoreQueryFilters().AsNoTracking().SingleAsync(f => f.Id == first.AvatarFileId);
        old.IsDeleted.Should().BeTrue();

        var removed = await Profile().RemoveAvatarAsync();
        removed.AvatarFileId.Should().BeNull();
        removed.AvatarUrl.Should().BeNull();
        (await _db.FileEntries.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Avatar_upload_rejects_non_image()
    {
        var act = () => Profile().UploadAvatarAsync(
            new FileUpload("a.pdf", "application/pdf", 10, () => new MemoryStream(new byte[10])));

        await act.Should().ThrowAsync<ValidationException>();
        (await Profile().GetAsync()).AvatarFileId.Should().BeNull();
    }

    // ---- Clients ----

    private static ClientRequest NewClient(string phone, string name = "Trần B") =>
        new() { FullName = name, PhoneNumber = phone };

    [Fact]
    public async Task Create_client_normalizes_phone_and_rejects_duplicate_for_same_owner()
    {
        var dto = await Clients().CreateAsync(NewClient("0912.345.678"));
        dto.PhoneNumber.Should().Be("+84912345678");
        dto.IsActive.Should().BeTrue();

        var dup = () => Clients().CreateAsync(NewClient("+84 912 345 678"));
        (await dup.Should().ThrowAsync<ConflictException>()).Which.Message
            .Should().Be("Số điện thoại đã được sử dụng!");

        // Another owner may register the same tenant phone (unique per owner).
        var otherOwner = Guid.NewGuid();
        await Clients(NewDb(otherOwner), otherOwner).CreateAsync(NewClient("0912345678"));
    }

    [Fact]
    public async Task Update_client_keeps_own_phone_and_rejects_another_clients_phone()
    {
        var a = await Clients().CreateAsync(NewClient("0912000001", "A"));
        await Clients().CreateAsync(NewClient("0912000002", "B"));

        var updated = await Clients().UpdateAsync(new ClientRequest
        {
            Id = a.Id, FullName = "A2", PhoneNumber = "0912000001", IsActive = false,
        });
        updated.FullName.Should().Be("A2");
        updated.IsActive.Should().BeFalse();

        var clash = () => Clients().UpdateAsync(new ClientRequest { Id = a.Id, FullName = "A", PhoneNumber = "0912000002" });
        await clash.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task List_clients_is_owner_scoped_and_searchable_by_name_or_local_phone()
    {
        await Clients().CreateAsync(NewClient("0912000001", "Nguyễn An"));
        await Clients().CreateAsync(NewClient("0987000002", "Lê Bình"));
        var otherOwner = Guid.NewGuid();
        await Clients(NewDb(otherOwner), otherOwner).CreateAsync(NewClient("0912000001", "Người lạ"));

        (await Clients().ListAsync(new PagedQuery())).Total.Should().Be(2);
        (await Clients().ListAsync(new PagedQuery { GlobalKey = "bình" })).Items.Single().FullName.Should().Be("Lê Bình");
        (await Clients().ListAsync(new PagedQuery { GlobalKey = "0912" })).Items.Single().FullName.Should().Be("Nguyễn An");
        await Clients().Invoking(s => s.GetAsync(Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
    }

    private async Task LinkToContract(Guid clientId, ContractStatus status)
    {
        var p = new Property { Id = Guid.NewGuid(), OwnerId = _me, Name = "Nhà", Address = "x", PaymentDate = 5 };
        var room = new Room { Id = Guid.NewGuid(), PropertyId = p.Id, Name = "Phòng 1", DefaultPaymentDueDay = 5 };
        var contract = new Contract
        {
            Id = Guid.NewGuid(), PropertyId = p.Id, RoomId = room.Id, Code = Guid.NewGuid().ToString("N"),
            Status = status, StartDate = new DateOnly(2026, 1, 1), PaymentDueDay = 5,
        };
        _db.AddRange(p, room, contract, new ContractClient
        {
            ContractId = contract.Id, ClientId = clientId, PropertyId = p.Id, Name = "x", IsLandlordClient = true,
        });
        await _db.SaveChangesAsync();
    }

    [Theory]
    [InlineData(ContractStatus.ACTIVE)]
    [InlineData(ContractStatus.PENDING_START)]
    [InlineData(ContractStatus.WAITING_PAYMENT_INVOICE)]
    public async Task Delete_client_is_blocked_while_in_a_live_contract(ContractStatus status)
    {
        var client = await Clients().CreateAsync(NewClient("0912000001"));
        await LinkToContract(client.Id, status);

        var act = () => Clients().DeleteAsync(client.Id);

        (await act.Should().ThrowAsync<BusinessException>()).Which.Message
            .Should().Be("Khách thuê đang có hợp đồng hiệu lực, không thể xóa");
    }

    [Fact]
    public async Task Delete_client_with_only_past_contracts_deactivates_otherwise_removes()
    {
        var past = await Clients().CreateAsync(NewClient("0912000001"));
        await LinkToContract(past.Id, ContractStatus.ENDED);
        var free = await Clients().CreateAsync(NewClient("0912000002"));

        await Clients().DeleteAsync(past.Id);
        await Clients().DeleteAsync(free.Id);

        (await Clients().GetAsync(past.Id)).IsActive.Should().BeFalse();
        (await _db.Clients.AnyAsync(c => c.Id == free.Id)).Should().BeFalse();
        (await Clients().ComboAsync()).Should().BeEmpty();
    }

    // ---- Locations ----

    [Fact]
    public async Task Location_combos_filter_by_parent_code()
    {
        _db.Provinces.Add(new Province { Code = "01", Name = "Hà Nội", FullName = "Thành phố Hà Nội" });
        _db.Districts.AddRange(
            new District { Code = "002", Name = "Hoàn Kiếm", FullName = "Quận Hoàn Kiếm", ProvinceCode = "01" },
            new District { Code = "001", Name = "Ba Đình", FullName = "Quận Ba Đình", ProvinceCode = "01" });
        _db.Wards.Add(new Ward { Code = "00001", Name = "Phúc Xá", FullName = "Phường Phúc Xá", DistrictCode = "001" });
        await _db.SaveChangesAsync();
        var sut = new LocationService(NewDb(null));

        var provinces = await sut.ProvincesAsync();
        provinces.Single().Label.Should().Be("Thành phố Hà Nội");
        provinces.Single().Value.Should().Be("01");
        provinces.Single().Extra.Should().Be(new LocationExtra("Hà Nội"));
        (await sut.DistrictsAsync("01")).Select(d => d.Value).Should().Equal("001", "002");
        (await sut.WardsAsync("001")).Single().Label.Should().Be("Phường Phúc Xá");
        (await sut.DistrictsAsync("99")).Should().BeEmpty();
    }
}
