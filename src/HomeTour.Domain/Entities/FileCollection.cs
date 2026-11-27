using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class FileCollection : BaseEntity
{
    public string Name { get; set; } = null!;
    public string Category { get; set; } = null!;
    public string? RelatedEntityType { get; set; }
    public Guid? RelatedEntityId { get; set; }
    public bool IsPublic { get; set; }
    public Guid? PropertyId { get; set; }
    public Guid OwnerId { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public User Owner { get; set; } = null!;
    public ICollection<FileEntry> Entries { get; set; } = new List<FileEntry>();
}
