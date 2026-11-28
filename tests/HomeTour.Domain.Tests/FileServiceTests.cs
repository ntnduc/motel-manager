using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Common.Paging;
using HomeTour.Application.Files;
using HomeTour.Application.Rooms;
using HomeTour.Domain.Entities;
using HomeTour.Infrastructure.Files;
using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Queries;
using HomeTour.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HomeTour.Domain.Tests;

public class FileServiceTests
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

    internal class MemoryStorage : IFileStorage
    {
        public Dictionary<string, byte[]> Files { get; } = new();

        public async Task SaveAsync(string relativePath, Stream content, CancellationToken ct = default)
        {
            using var ms = new MemoryStream();
            await content.CopyToAsync(ms, ct);
            Files[relativePath] = ms.ToArray();
        }

        public Stream? OpenRead(string relativePath) =>
            Files.TryGetValue(relativePath, out var bytes) ? new MemoryStream(bytes) : null;

        public Task DeleteAsync(string relativePath, CancellationToken ct = default)
        {
            Files.Remove(relativePath);
            return Task.CompletedTask;
        }
    }

    private readonly Guid _me = Guid.NewGuid();
    private readonly string _dbName = Guid.NewGuid().ToString();
    private readonly MemoryStorage _storage = new();
    private readonly AppDbContext _db;
    private readonly FileService _sut;

    public FileServiceTests()
    {
        _db = NewDb(_me);
        _sut = NewService(_db, _me);
    }

    private AppDbContext NewDb(Guid? user) => new(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_dbName).Options, new FakeUser(user));

    private FileService NewService(AppDbContext db, Guid? user) =>
        new(db, _storage, new FakeUser(user), new PropertyAccessGuard(db, new FakeUser(user)), new FixedClock());

    private static FileUpload Upload(string name, string mime, int size = 100) =>
        new(name, mime, size, () => new MemoryStream(new byte[size]));

    private async Task<Room> AddRoom()
    {
        var p = new Property { OwnerId = _me, Name = "Nhà A", Address = "x", PaymentDate = 5 };
        var r = new Room { Property = p, Name = "Phòng 1", RentAmount = 1, DefaultPaymentDueDay = 5 };
        _db.Rooms.Add(r);
        await _db.SaveChangesAsync();
        return r;
    }

    [Fact]
    public async Task Upload_stores_uuid_named_file_with_metadata()
    {
        var dto = await _sut.UploadAsync(new FileUploadRequest { Category = "avatar" }, Upload("me.PNG", "image/png"));

        dto.OriginalName.Should().Be("me.PNG");
        dto.Extension.Should().Be("png");
        dto.FileName.Should().MatchRegex("^[0-9a-f]{32}\\.png$");
        dto.IsPublic.Should().BeTrue();
        dto.CollectionId.Should().BeNull();
        dto.Url.Should().Be($"/api/files/{dto.Id}");
        _storage.Files.Keys.Should().ContainSingle().Which.Should().Be($"avatar/2026/02/{dto.FileName}");
    }

    [Theory]
    [InlineData("avatar", "a.pdf", "application/pdf", 100)]        // extension not allowed
    [InlineData("avatar", "a.png", "image/jpeg", 100)]             // mime does not match extension
    [InlineData("avatar", "a.png", "image/png", 5 * 1024 * 1024 + 1)] // > 5 MB
    [InlineData("contract", "c.pdf", "application/pdf", 20 * 1024 * 1024 + 1)]
    [InlineData("room", "r.webp", "image/webp", 10 * 1024 * 1024 + 1)]
    [InlineData("unknown", "a.png", "image/png", 100)]
    public async Task Upload_rejects_files_outside_category_limits(string category, string name, string mime, int size)
    {
        var act = () => _sut.UploadAsync(new FileUploadRequest { Category = category }, Upload(name, mime, size));

        await act.Should().ThrowAsync<ValidationException>();
        _storage.Files.Should().BeEmpty();
    }

    [Fact]
    public async Task Contract_pdf_up_to_20MB_is_private_by_default()
    {
        var dto = await _sut.UploadAsync(new FileUploadRequest { Category = "contract" },
            Upload("hd.pdf", "application/pdf", 20 * 1024 * 1024));

        dto.IsPublic.Should().BeFalse();
    }

    [Fact]
    public async Task Upload_without_file_or_over_10_files_is_rejected()
    {
        var none = () => _sut.UploadAsync(new FileUploadRequest { Category = "room" }, null);
        var tooMany = () => _sut.UploadManyAsync(new FileUploadRequest { Category = "room" },
            Enumerable.Range(0, 11).Select(i => Upload($"{i}.jpg", "image/jpeg")).ToList());

        (await none.Should().ThrowAsync<ValidationException>()).Which.Message.Should().Be("Vui lòng chọn tệp tải lên");
        (await tooMany.Should().ThrowAsync<ValidationException>()).Which.Message
            .Should().Be("Tối đa 10 tệp mỗi lần tải lên");
    }

    [Fact]
    public async Task Upload_multiple_creates_one_collection_and_appends_in_order()
    {
        var first = await _sut.UploadManyAsync(new FileUploadRequest { Category = "property", Name = "Ảnh nhà" },
            [Upload("1.jpg", "image/jpeg"), Upload("2.jpg", "image/jpeg")]);
        var second = await _sut.UploadManyAsync(
            new FileUploadRequest { Category = "property", CollectionId = first.Id }, [Upload("3.jpg", "image/jpeg")]);

        first.Name.Should().Be("Ảnh nhà");
        second.Id.Should().Be(first.Id);
        second.Files.Select(f => (f.OriginalName, f.Order)).Should().Equal(("1.jpg", 0), ("2.jpg", 1), ("3.jpg", 2));
    }

    [Fact]
    public async Task Room_upload_creates_and_then_reuses_the_room_image_collection()
    {
        var room = await AddRoom();
        var req = new FileUploadRequest { Category = "room", RelatedEntityId = room.Id };

        var a = await _sut.UploadAsync(req, Upload("a.jpg", "image/jpeg"));
        var b = await _sut.UploadManyAsync(req, [Upload("b.png", "image/png")]);

        var saved = await _db.Rooms.AsNoTracking().SingleAsync();
        saved.ImageCollectionId.Should().Be(a.CollectionId).And.Be(b.Id);
        b.RelatedEntityType.Should().Be("room");
        b.PropertyId.Should().Be(room.PropertyId);

        var roomService = new RoomAppService(_db, new PropertyAccessGuard(_db, new FakeUser(_me)),
            new RoomSignalQuery(_db), new FixedClock());
        var detail = await roomService.GetAsync(room.Id);
        detail.ImageUrls.Should().Equal($"/api/files/{a.Id}", $"/api/files/{b.Files[1].Id}");
        (await roomService.ListAsync(new PagedQuery())).Items.Single().ImageUrls.Should().HaveCount(2);

        // Updating the room without imageCollectionId keeps the images attached.
        await roomService.UpdateAsync(new RoomRequest { Id = room.Id, Name = "Phòng 1", RentAmount = 1 });
        (await roomService.GetAsync(room.Id)).ImageUrls.Should().HaveCount(2);
    }

    [Fact]
    public async Task Room_upload_for_a_foreign_room_is_not_found()
    {
        var other = Guid.NewGuid();
        var p = new Property { OwnerId = other, Name = "B", Address = "x", PaymentDate = 5 };
        var room = new Room { Property = p, Name = "Phòng 1", DefaultPaymentDueDay = 5 };
        _db.Rooms.Add(room);
        await _db.SaveChangesAsync();

        var act = () => _sut.UploadAsync(new FileUploadRequest { Category = "room", RelatedEntityId = room.Id },
            Upload("a.jpg", "image/jpeg"));

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Public_file_is_readable_anonymously_private_only_by_owner()
    {
        var pub = await _sut.UploadAsync(new FileUploadRequest { Category = "avatar" }, Upload("a.png", "image/png"));
        var priv = await _sut.UploadAsync(new FileUploadRequest { Category = "contract" },
            Upload("c.pdf", "application/pdf"));

        var anonymous = NewService(NewDb(null), null);
        var content = await anonymous.OpenAsync(pub.Id);
        content.MimeType.Should().Be("image/png");
        content.OriginalName.Should().Be("a.png");
        await anonymous.Invoking(s => s.OpenAsync(priv.Id)).Should().ThrowAsync<NotFoundException>();

        var stranger = NewService(NewDb(Guid.NewGuid()), Guid.NewGuid());
        await stranger.Invoking(s => s.OpenAsync(priv.Id)).Should().ThrowAsync<NotFoundException>();
        await stranger.Invoking(s => s.DeleteAsync(pub.Id)).Should().ThrowAsync<NotFoundException>();

        (await _sut.OpenAsync(priv.Id)).MimeType.Should().Be("application/pdf");
    }

    [Fact]
    public async Task Delete_is_soft_and_hides_the_file()
    {
        var dto = await _sut.UploadManyAsync(new FileUploadRequest { Category = "room" },
            [Upload("a.jpg", "image/jpeg"), Upload("b.jpg", "image/jpeg")]);

        await _sut.DeleteAsync(dto.Files[0].Id);

        var row = await _db.FileEntries.IgnoreQueryFilters().AsNoTracking().SingleAsync(f => f.Id == dto.Files[0].Id);
        row.IsDeleted.Should().BeTrue();
        row.DeletedAt.Should().NotBeNull();
        (await _sut.GetCollectionAsync(dto.Id)).Files.Select(f => f.OriginalName).Should().Equal("b.jpg");
        await NewService(NewDb(null), null).Invoking(s => s.OpenAsync(dto.Files[0].Id))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Collections_are_scoped_to_the_owner_and_found_by_entity()
    {
        var entityId = Guid.NewGuid();
        var dto = await _sut.UploadManyAsync(new FileUploadRequest
        {
            Category = "contract", RelatedEntityType = "Contract", RelatedEntityId = entityId,
        }, [Upload("c.pdf", "application/pdf")]);

        (await _sut.GetByEntityAsync("contract", entityId, null)).Should().ContainSingle(c => c.Id == dto.Id);
        (await _sut.GetByEntityAsync("contract", entityId, "room")).Should().BeEmpty();

        var stranger = NewService(NewDb(Guid.NewGuid()), Guid.NewGuid());
        await stranger.Invoking(s => s.GetCollectionAsync(dto.Id)).Should().ThrowAsync<NotFoundException>();
        await stranger.Invoking(s => s.UploadAsync(
                new FileUploadRequest { Category = "contract", CollectionId = dto.Id }, Upload("x.pdf", "application/pdf")))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Local_storage_rejects_paths_outside_the_root()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var storage = new LocalFileStorage(Options.Create(new FileStorageOptions { RootPath = root }));
        try
        {
            await storage.SaveAsync("room/2026/02/a.jpg", new MemoryStream([1, 2, 3]));
            using (var s = storage.OpenRead("room/2026/02/a.jpg")) s!.Length.Should().Be(3);
            storage.OpenRead("room/missing.jpg").Should().BeNull();
            storage.Invoking(s => s.OpenRead("../escape.txt")).Should().Throw<InvalidOperationException>();
            await storage.DeleteAsync("room/2026/02/a.jpg");
            storage.OpenRead("room/2026/02/a.jpg").Should().BeNull();
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
