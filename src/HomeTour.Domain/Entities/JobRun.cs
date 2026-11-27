using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class JobRun : BaseEntity
{
    public string JobName { get; set; } = null!;
    public DateTime StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    /// <summary>SUCCESS or FAILED.</summary>
    public string Status { get; set; } = null!;
    /// <summary>Raw JSON text (jsonb column): counts per transition.</summary>
    public string? Summary { get; set; }
    public string? Error { get; set; }
}
