using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class Property : BaseEntity
{
    public Guid OwnerId { get; set; }
    public string Name { get; set; } = null!;
    public string Address { get; set; } = null!;
    public string ProvinceCode { get; set; } = null!;
    public string DistrictCode { get; set; } = null!;
    public string WardCode { get; set; } = null!;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public decimal DefaultRoomRent { get; set; }
    public int? NumberFloor { get; set; }
    public int TotalRoom { get; set; }
    /// <summary>Day of month (1..31) invoices are due.</summary>
    public int PaymentDate { get; set; } = 5;

    public User Owner { get; set; } = null!;
    public Province? Province { get; set; }
    public District? District { get; set; }
    public Ward? Ward { get; set; }
    public ICollection<Room> Rooms { get; set; } = new List<Room>();
    public ICollection<PropertyService> PropertyServices { get; set; } = new List<PropertyService>();
}
