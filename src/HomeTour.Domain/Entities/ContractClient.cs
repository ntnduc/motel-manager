using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class ContractClient : BaseEntity
{
    public Guid ContractId { get; set; }
    public Guid ClientId { get; set; }
    /// <summary>Denormalized for the global ownership filter.</summary>
    public Guid PropertyId { get; set; }
    public string Name { get; set; } = null!;
    /// <summary>True for the primary tenant.</summary>
    public bool IsLandlordClient { get; set; }
    public DateOnly? MoveInDate { get; set; }
    public DateOnly? MoveOutDate { get; set; }
    public bool IsActiveInContract { get; set; } = true;

    public Contract Contract { get; set; } = null!;
    public Client Client { get; set; } = null!;
}
