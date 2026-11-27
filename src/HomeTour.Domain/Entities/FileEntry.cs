using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class FileEntry : BaseEntity
{
    public string OriginalName { get; set; } = null!;
    /// <summary>Stored name (uuid-based).</summary>
    public string FileName { get; set; } = null!;
    public string MimeType { get; set; } = null!;
    public long FileSize { get; set; }
    public string Extension { get; set; } = string.Empty;
    public string FilePath { get; set; } = null!;
    public int Order { get; set; }
    public bool IsPublic { get; set; }
    public Guid? CollectionId { get; set; }
    public string Category { get; set; } = string.Empty;
    /// <summary>Denormalized owner for the global ownership filter.</summary>
    public Guid OwnerId { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public FileCollection? Collection { get; set; }
}
