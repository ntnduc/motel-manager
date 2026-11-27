using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class PropertyService : BaseEntity
{
    public Guid PropertyId { get; set; }
    public Guid ServiceId { get; set; }
    public string Name { get; set; } = null!;
    public decimal Price { get; set; }
    public ServiceCalculationMethod CalculationMethod { get; set; }

    public Property Property { get; set; } = null!;
    public Service Service { get; set; } = null!;
}
