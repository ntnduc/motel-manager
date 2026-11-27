using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class Room : BaseEntity
{
    public Guid PropertyId { get; set; }
    public string Name { get; set; } = null!;
    public decimal? Area { get; set; }
    public decimal RentAmount { get; set; }
    public int? MaxOccupancy { get; set; }
    public RoomStatus Status { get; set; } = RoomStatus.AVAILABLE;
    public int? Floor { get; set; }
    public decimal DefaultDepositAmount { get; set; }
    public int DefaultPaymentDueDay { get; set; }
    public string? Description { get; set; }
    public bool IsPrepaidRoom { get; set; } = true;
    public Guid? ImageCollectionId { get; set; }

    public Property Property { get; set; } = null!;
    public FileCollection? ImageCollection { get; set; }
    public ICollection<Contract> Contracts { get; set; } = new List<Contract>();
}
