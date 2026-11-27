using HomeTour.Domain.Enums;

namespace HomeTour.Application.Properties;

/// <summary>One service line submitted with property create/update.</summary>
public class PropertyServiceItem
{
    /// <summary>PropertyService id (existing mapping).</summary>
    public Guid? Id { get; set; }
    public bool IsNew { get; set; }
    /// <summary>Catalog service id; null with IsNew = create a custom service.</summary>
    public Guid? ServiceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public ServiceCalculationMethod CalculationMethod { get; set; }
}
