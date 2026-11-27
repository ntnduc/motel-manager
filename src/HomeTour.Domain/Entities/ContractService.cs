using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class ContractService : BaseEntity
{
    public Guid ContractId { get; set; }
    /// <summary>Denormalized for the global ownership filter.</summary>
    public Guid PropertyId { get; set; }
    public string Name { get; set; } = null!;
    public decimal Price { get; set; }
    public ServiceCalculationMethod CalculationMethod { get; set; }
    public bool IsEnabled { get; set; } = true;
    /// <summary>Last meter reading or quantity.</summary>
    public decimal? HelperValue { get; set; }
    public string? Notes { get; set; }

    public Contract Contract { get; set; } = null!;
}
