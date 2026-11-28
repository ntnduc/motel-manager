namespace HomeTour.Application.Files;

/// <summary>An uploaded file as handed over by the API layer (keeps IFormFile out of the application).</summary>
public sealed record FileUpload(string FileName, string ContentType, long Length, Func<Stream> OpenReadStream);

/// <summary>Upload metadata (multipart form fields next to the file(s)).</summary>
public class FileUploadRequest
{
    /// <summary>avatar | contract | property | room.</summary>
    public string Category { get; set; } = string.Empty;
    /// <summary>Existing collection to append to; must be owned by the current user.</summary>
    public Guid? CollectionId { get; set; }
    /// <summary>Entity the collection belongs to (e.g. "room"); with RelatedEntityId the collection is reused.</summary>
    public string? RelatedEntityType { get; set; }
    public Guid? RelatedEntityId { get; set; }
    public Guid? PropertyId { get; set; }
    /// <summary>Null = category default (images public, contracts private).</summary>
    public bool? IsPublic { get; set; }
    /// <summary>Name of a new collection; defaults to the category.</summary>
    public string? Name { get; set; }
}

public record FileEntryDto(
    Guid Id,
    string OriginalName,
    string FileName,
    string MimeType,
    long FileSize,
    string Extension,
    int Order,
    bool IsPublic,
    Guid? CollectionId,
    string Category,
    string Url,
    DateTime CreatedAt);

public record FileCollectionDto(
    Guid Id,
    string Name,
    string Category,
    string? RelatedEntityType,
    Guid? RelatedEntityId,
    bool IsPublic,
    Guid? PropertyId,
    IReadOnlyList<FileEntryDto> Files);

/// <summary>Stored file content for streaming back to the client.</summary>
public sealed record FileContent(Stream Content, string MimeType, string OriginalName);
