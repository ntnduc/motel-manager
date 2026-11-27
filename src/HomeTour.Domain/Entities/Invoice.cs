using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class Invoice : BaseEntity
{
    public Guid ContractId { get; set; }
    public Guid RoomId { get; set; }
    public Guid PropertyId { get; set; }
    public string Code { get; set; } = null!;
    public DateOnly BillingPeriodStart { get; set; }
    public DateOnly BillingPeriodEnd { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public decimal CarriedOverAmount { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.DRAFT;
    public string? Notes { get; set; }
    /// <summary>Previous invoice whose debt was rolled into this one.</summary>
    public Guid? PreInvoiceId { get; set; }

    public Contract Contract { get; set; } = null!;
    public Room Room { get; set; } = null!;
    public Property Property { get; set; } = null!;
    public Invoice? PreInvoice { get; set; }
    public ICollection<InvoiceItem> Items { get; set; } = new List<InvoiceItem>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
