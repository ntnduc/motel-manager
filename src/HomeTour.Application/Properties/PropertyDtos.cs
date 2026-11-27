using HomeTour.Domain.Enums;

namespace HomeTour.Application.Properties;

public class PropertyRequest
{
    /// <summary>Required for update (id in body), ignored on create.</summary>
    public Guid? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string? ProvinceCode { get; set; }
    public string? DistrictCode { get; set; }
    public string? WardCode { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public decimal DefaultRoomRent { get; set; }
    public int? NumberFloor { get; set; }
    public int TotalRoom { get; set; }
    /// <summary>Decimal so a non-integer value reaches the validator instead of failing binding. Null = 5.</summary>
    public decimal? PaymentDate { get; set; }
    public List<PropertyServiceItem> Services { get; set; } = new();
    public List<Guid> RemoveServiceIds { get; set; } = new();
}

public record PropertyServiceDto(
    Guid Id, Guid ServiceId, string Name, decimal Price, ServiceCalculationMethod CalculationMethod);

public record PropertyDto(
    Guid Id,
    string Name,
    string Address,
    string FullAddress,
    string? ProvinceCode,
    string? DistrictCode,
    string? WardCode,
    double? Latitude,
    double? Longitude,
    decimal DefaultRoomRent,
    int? NumberFloor,
    int TotalRoom,
    int PaymentDate,
    PropertyRoomsStatus StatusRooms);

public record PropertyDetailDto(
    Guid Id,
    string Name,
    string Address,
    string FullAddress,
    string? ProvinceCode,
    string? DistrictCode,
    string? WardCode,
    double? Latitude,
    double? Longitude,
    decimal DefaultRoomRent,
    int? NumberFloor,
    int TotalRoom,
    int PaymentDate,
    PropertyRoomsStatus StatusRooms,
    IReadOnlyList<PropertyServiceDto> Services);
