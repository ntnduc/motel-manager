using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;

namespace HomeTour.Application.Rooms;

public class RoomRequest
{
    /// <summary>Required for update (id in body), ignored on create.</summary>
    public Guid? Id { get; set; }
    /// <summary>Required on create; ignored on update (a room cannot move between properties).</summary>
    public Guid? PropertyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal? Area { get; set; }
    public decimal RentAmount { get; set; }
    public int? MaxOccupancy { get; set; }
    public int? Floor { get; set; }
    public decimal DefaultDepositAmount { get; set; }
    /// <summary>Null = 5.</summary>
    public int? DefaultPaymentDueDay { get; set; }
    public string? Description { get; set; }
    public bool IsPrepaidRoom { get; set; } = true;
    public Guid? ImageCollectionId { get; set; }
    /// <summary>Update only; null = unchanged. Limited to AVAILABLE/MAINTENANCE/UNAVAILABLE transitions.</summary>
    public RoomStatus? Status { get; set; }
}

/// <summary>Room row with the computed room actions (spec 8.1).</summary>
public record RoomDto(
    Guid Id,
    Guid PropertyId,
    string PropertyName,
    string Name,
    decimal? Area,
    decimal RentAmount,
    int? MaxOccupancy,
    RoomStatus Status,
    int? Floor,
    decimal DefaultDepositAmount,
    int DefaultPaymentDueDay,
    string? Description,
    bool IsPrepaidRoom,
    Guid? ImageCollectionId,
    IReadOnlyList<RoomAction> Actions,
    int PendingTaskCount,
    bool HasOverdueAlert,
    string? OverdueAlertMessage,
    // Urls of the room images (category room), in upload order.
    IReadOnlyList<string> ImageUrls);

/// <summary>Service line for a new contract: from the latest contract (Id = contract service id) or the property.</summary>
public record RoomServiceDto(
    Guid Id,
    Guid? ServiceId,
    string Name,
    decimal Price,
    ServiceCalculationMethod CalculationMethod,
    bool IsEnabled,
    decimal? HelperValue);

public record RoomPropertyRef(Guid Id, string Name);

public record RoomServicesDto(RoomDto Room, RoomPropertyRef Property, IReadOnlyList<RoomServiceDto> Services);

public record RoomComboExtra(Guid PropertyId, string PropertyName, decimal RentAmount, RoomStatus Status);
