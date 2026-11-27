namespace HomeTour.Domain.Entities;

public class District
{
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string FullName { get; set; } = null!;
    public string ProvinceCode { get; set; } = null!;

    public Province Province { get; set; } = null!;
    public ICollection<Ward> Wards { get; set; } = new List<Ward>();
}
