using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

/// <summary>Immutable once created.</summary>
public class Payment : BaseEntity
{
    public Guid InvoiceId { get; set; }
    public Guid PropertyId { get; set; }
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public PaymentType Type { get; set; }
    /// <summary>Payment method code, default CASH.</summary>
    public string PaymentMethod { get; set; } = "CASH";
    public string? Notes { get; set; }

    public Invoice Invoice { get; set; } = null!;
}
