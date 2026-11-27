using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class Client : BaseEntity
{
    public Guid OwnerId { get; set; }
    public string FullName { get; set; } = null!;
    /// <summary>Normalized to +84 form.</summary>
    public string PhoneNumber { get; set; } = null!;
    public string? Email { get; set; }
    public string? IdCardNumber { get; set; }
    public string? PermanentAddress { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? ProfilePictureURL { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }

    public User Owner { get; set; } = null!;
    public ICollection<ContractClient> ContractClients { get; set; } = new List<ContractClient>();
}
