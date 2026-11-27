using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class Contract : BaseEntity
{
    public Guid PropertyId { get; set; }
    public string Code { get; set; } = null!;
    public Guid RoomId { get; set; }
    public int PartnerClientCount { get; set; }
    public DateOnly StartDate { get; set; }
    /// <summary>Null = open-ended.</summary>
    public DateOnly? EndDate { get; set; }
    public decimal RentAmountAgreed { get; set; }
    public decimal DepositAmountPaid { get; set; }
    public int PaymentDueDay { get; set; }
    public string? ContractScanURL { get; set; }
    public bool IsPrepaidRoom { get; set; } = true;
    public ContractStatus Status { get; set; } = ContractStatus.DRAFT;
    public string? Notes { get; set; }
    public bool CarryDebtToNextInvoice { get; set; }

    public Property Property { get; set; } = null!;
    public Room Room { get; set; } = null!;
    public ICollection<ContractClient> Clients { get; set; } = new List<ContractClient>();
    public ICollection<ContractService> Services { get; set; } = new List<ContractService>();
    public ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();
    public ICollection<ContractChangeLog> ChangeLogs { get; set; } = new List<ContractChangeLog>();
}
