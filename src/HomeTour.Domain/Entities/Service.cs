using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class Service : BaseEntity
{
    public string Name { get; set; } = null!;
    /// <summary>Accent-stripped name, set automatically.</summary>
    public string NameSlug { get; set; } = string.Empty;
    public ServiceCalculationMethod CalculationMethod { get; set; }
    public string Icon { get; set; } = string.Empty;
    public string DefaultUnitName { get; set; } = string.Empty;
    public bool IsDefaultSelected { get; set; }
    public bool IsActive { get; set; } = true;
    public decimal Price { get; set; }
    /// <summary>Null = system default service; set = custom service of that user.</summary>
    public Guid? OwnerId { get; set; }

    public User? Owner { get; set; }
}
