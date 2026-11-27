using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class CodeSequence : BaseEntity
{
    public string Code { get; set; } = null!;
    public Guid PropertyId { get; set; }
    public string CurrentValue { get; set; } = string.Empty;
    public long Counter { get; set; }
    public DateOnly? LastResetDate { get; set; }

    public Property Property { get; set; } = null!;
}
