using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Files;

public class FileService(
    IAppDbContext db,
    IFileStorage storage,
    ICurrentUser currentUser,
    IPropertyAccessGuard guard,
    IClock clock) : IFileService
{
    public const string RoomEntityType = "room";

    /// <summary>Relative URL serving the file content (anonymous for public files).</summary>
    public static string UrlFor(Guid fileId) => $"/api/files/{fileId}";

    public async Task<FileEntryDto> UploadAsync(FileUploadRequest request, FileUpload? file, CancellationToken ct = default)
    {
        var entries = await StoreAsync(request, file is null ? [] : [file], createCollection: false, ct);
        return ToDto(entries.Single());
    }

    public async Task<FileCollectionDto> UploadManyAsync(
        FileUploadRequest request, IReadOnlyList<FileUpload> files, CancellationToken ct = default)
    {
        var entries = await StoreAsync(request, files, createCollection: true, ct);
        return await GetCollectionAsync(entries[0].CollectionId!.Value, ct);
    }

    public async Task<FileCollectionDto> GetCollectionAsync(Guid id, CancellationToken ct = default)
    {
        var collection = await db.FileCollections.AsNoTracking().Include(c => c.Entries)
            .FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException();
        return ToDto(collection);
    }

    public async Task<IReadOnlyList<FileCollectionDto>> GetByEntityAsync(
        string relatedEntityType, Guid relatedEntityId, string? category, CancellationToken ct = default)
    {
        var type = relatedEntityType.Trim().ToLowerInvariant();
        var query = db.FileCollections.AsNoTracking().Include(c => c.Entries)
            .Where(c => c.RelatedEntityType == type && c.RelatedEntityId == relatedEntityId);
        if (!string.IsNullOrWhiteSpace(category))
        {
            var cat = category.Trim().ToLowerInvariant();
            query = query.Where(c => c.Category == cat);
        }
        var collections = await query.OrderBy(c => c.CreatedAt).ToListAsync(ct);
        return collections.Select(ToDto).ToList();
    }

    public async Task<FileContent> OpenAsync(Guid id, CancellationToken ct = default)
    {
        // Filters are bypassed so public files work anonymously; soft delete and ownership are re-applied here.
        var me = currentUser.UserId;
        var entry = await db.FileEntries.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == id && !f.IsDeleted && (f.IsPublic || f.OwnerId == me), ct)
            ?? throw new NotFoundException();
        var stream = storage.OpenRead(entry.FilePath) ?? throw new NotFoundException();
        return new FileContent(stream, entry.MimeType, entry.OriginalName);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var entry = await db.FileEntries.FirstOrDefaultAsync(f => f.Id == id, ct) ?? throw new NotFoundException();
        entry.IsDeleted = true;
        entry.DeletedAt = clock.Now;
        await db.SaveChangesAsync(ct);
    }

    private async Task<IReadOnlyList<FileEntry>> StoreAsync(
        FileUploadRequest request, IReadOnlyList<FileUpload> files, bool createCollection, CancellationToken ct)
    {
        var ownerId = currentUser.UserId ?? throw new UnauthorizedException();
        var category = request.Category.Trim().ToLowerInvariant();
        var rule = FileCategories.Find(category) ?? throw Invalid("category", "Danh mục tệp không hợp lệ");
        if (files.Count == 0) throw Invalid("files", "Vui lòng chọn tệp tải lên");
        if (files.Count > FileCategories.MaxFilesPerRequest)
            throw Invalid("files", $"Tối đa {FileCategories.MaxFilesPerRequest} tệp mỗi lần tải lên");
        foreach (var f in files)
            if (FileCategories.Validate(rule, f.FileName, f.ContentType, f.Length) is { } error)
                throw Invalid("files", $"{f.FileName}: {error}");

        if (request.PropertyId is { } pid) await guard.EnsurePropertyAccessAsync(pid, ct);
        var isPublic = request.IsPublic ?? rule.PublicByDefault;
        var collection = await ResolveCollectionAsync(request, category, ownerId, isPublic, createCollection, ct);

        var nextOrder = collection is null
            ? 0
            : (await db.FileEntries.Where(f => f.CollectionId == collection.Id)
                .MaxAsync(f => (int?)f.Order, ct) ?? -1) + 1;

        var now = clock.Now;
        var entries = new List<FileEntry>();
        var stored = new List<string>();
        try
        {
            foreach (var f in files)
            {
                var ext = FileCategories.ExtensionOf(f.FileName);
                var fileName = $"{Guid.NewGuid():N}.{ext}";
                var path = $"{category}/{now:yyyy}/{now:MM}/{fileName}";
                await using (var content = f.OpenReadStream())
                    await storage.SaveAsync(path, content, ct);
                stored.Add(path);

                var entry = new FileEntry
                {
                    Id = Guid.NewGuid(),
                    OriginalName = Path.GetFileName(f.FileName),
                    FileName = fileName,
                    MimeType = f.ContentType.Split(';')[0].Trim().ToLowerInvariant(),
                    FileSize = f.Length,
                    Extension = ext,
                    FilePath = path,
                    Order = nextOrder++,
                    IsPublic = isPublic,
                    Collection = collection,
                    Category = category,
                    OwnerId = ownerId,
                };
                db.FileEntries.Add(entry);
                entries.Add(entry);
            }
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            // Do not leave orphan blobs behind when the upload fails half-way.
            foreach (var path in stored) await storage.DeleteAsync(path, CancellationToken.None);
            throw;
        }
        return entries;
    }

    // Collection precedence: explicit id, then the related entity's collection (room images are linked to the room),
    // then a new one when the caller wants a collection.
    private async Task<FileCollection?> ResolveCollectionAsync(FileUploadRequest request, string category,
        Guid ownerId, bool isPublic, bool createCollection, CancellationToken ct)
    {
        if (request.CollectionId is { } collectionId)
            return await db.FileCollections.FirstOrDefaultAsync(c => c.Id == collectionId, ct)
                ?? throw new NotFoundException();

        var relatedType = request.RelatedEntityType?.Trim().ToLowerInvariant();
        if (category == FileCategories.Room && request.RelatedEntityId is not null) relatedType ??= RoomEntityType;

        if (relatedType == RoomEntityType && request.RelatedEntityId is { } roomId)
        {
            var room = await db.Rooms.FirstOrDefaultAsync(r => r.Id == roomId, ct) ?? throw new NotFoundException();
            if (room.ImageCollectionId is { } existingId
                && await db.FileCollections.FirstOrDefaultAsync(c => c.Id == existingId, ct) is { } existing)
                return existing;

            var created = NewCollection(request, category, ownerId, isPublic, RoomEntityType, room.Id, room.PropertyId);
            room.ImageCollectionId = created.Id;
            return created;
        }

        if (relatedType is not null && request.RelatedEntityId is { } relatedId)
            return await db.FileCollections.FirstOrDefaultAsync(c => c.RelatedEntityType == relatedType
                       && c.RelatedEntityId == relatedId && c.Category == category, ct)
                   ?? NewCollection(request, category, ownerId, isPublic, relatedType, relatedId, request.PropertyId);

        return createCollection
            ? NewCollection(request, category, ownerId, isPublic, null, null, request.PropertyId)
            : null;
    }

    private FileCollection NewCollection(FileUploadRequest request, string category, Guid ownerId, bool isPublic,
        string? relatedType, Guid? relatedId, Guid? propertyId)
    {
        var collection = new FileCollection
        {
            Id = Guid.NewGuid(),
            Name = string.IsNullOrWhiteSpace(request.Name) ? category : request.Name.Trim(),
            Category = category,
            RelatedEntityType = relatedType,
            RelatedEntityId = relatedId,
            IsPublic = isPublic,
            PropertyId = propertyId,
            OwnerId = ownerId,
        };
        db.FileCollections.Add(collection);
        return collection;
    }

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] }, message);

    internal static FileEntryDto ToDto(FileEntry f) => new(
        f.Id, f.OriginalName, f.FileName, f.MimeType, f.FileSize, f.Extension, f.Order, f.IsPublic, f.CollectionId,
        f.Category, UrlFor(f.Id), f.CreatedAt);

    private static FileCollectionDto ToDto(FileCollection c) => new(
        c.Id, c.Name, c.Category, c.RelatedEntityType, c.RelatedEntityId, c.IsPublic, c.PropertyId,
        c.Entries.Where(f => !f.IsDeleted).OrderBy(f => f.Order).Select(ToDto).ToList());
}
