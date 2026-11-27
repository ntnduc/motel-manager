using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class ContractChangeLog : BaseEntity
{
    public Guid ContractId { get; set; }
    public Guid PropertyId { get; set; }
    public ChangeType ChangeType { get; set; }
    public string ChangeReason { get; set; } = string.Empty;
    /// <summary>Raw JSON text (jsonb column).</summary>
    public string? Metadata { get; set; }
    public ChangeActor Actor { get; set; } = ChangeActor.USER;

    public Contract Contract { get; set; } = null!;
    public ICollection<ContractChangeDetail> Details { get; set; } = new List<ContractChangeDetail>();
}
