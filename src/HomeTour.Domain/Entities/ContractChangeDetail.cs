using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class ContractChangeDetail : BaseEntity
{
    public Guid ChangeLogId { get; set; }
    public Guid ContractId { get; set; }
    public Guid PropertyId { get; set; }
    public string Field { get; set; } = null!;
    /// <summary>Raw JSON text (jsonb column).</summary>
    public string? OldValue { get; set; }
    /// <summary>Raw JSON text (jsonb column).</summary>
    public string? NewValue { get; set; }

    public ContractChangeLog ChangeLog { get; set; } = null!;
}
