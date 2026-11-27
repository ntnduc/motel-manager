namespace HomeTour.Domain.Entities;

/// <summary>Seeded location data; code is the primary key (no audit columns).</summary>
public class Province
{
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string FullName { get; set; } = null!;

    public ICollection<District> Districts { get; set; } = new List<District>();
}
