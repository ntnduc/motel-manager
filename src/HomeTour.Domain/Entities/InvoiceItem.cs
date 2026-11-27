using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class InvoiceItem : BaseEntity
{
    public Guid InvoiceId { get; set; }
    public Guid PropertyId { get; set; }
    public string Name { get; set; } = null!;
    public decimal Amount { get; set; }
    public InvoiceItemType Type { get; set; }
    public decimal? HelperValue { get; set; }
    public decimal? OldHelperValue { get; set; }
    public Guid? ContractServiceId { get; set; }
    public ServiceCalculationMethod? CalculationMethod { get; set; }
    /// <summary>Raw JSON text (jsonb column), e.g. carry-over reason.</summary>
    public string? Metadata { get; set; }

    public Invoice Invoice { get; set; } = null!;
    public ContractService? ContractService { get; set; }
}
