namespace HomeTour.Application.Files;

public interface IFileService
{
    /// <summary>Uploads one file; it joins a collection only when the request names one (id or related entity).</summary>
    Task<FileEntryDto> UploadAsync(FileUploadRequest request, FileUpload? file, CancellationToken ct = default);

    /// <summary>Uploads 1..10 files into one collection (the named one, or a new one).</summary>
    Task<FileCollectionDto> UploadManyAsync(
        FileUploadRequest request, IReadOnlyList<FileUpload> files, CancellationToken ct = default);

    Task<FileCollectionDto> GetCollectionAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<FileCollectionDto>> GetByEntityAsync(
        string relatedEntityType, Guid relatedEntityId, string? category, CancellationToken ct = default);

    /// <summary>Opens a file: public files for anyone, private ones for their owner only (404 otherwise).</summary>
    Task<FileContent> OpenAsync(Guid id, CancellationToken ct = default);

    /// <summary>Soft-deletes a file of the current user.</summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
