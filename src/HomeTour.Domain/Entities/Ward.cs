namespace HomeTour.Domain.Entities;

public class Ward
{
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string FullName { get; set; } = null!;
    public string DistrictCode { get; set; } = null!;

    public District District { get; set; } = null!;
}
