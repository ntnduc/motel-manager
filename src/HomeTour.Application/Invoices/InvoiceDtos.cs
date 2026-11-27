using HomeTour.Domain.Enums;

namespace HomeTour.Application.Invoices;

/// <summary>One invoice line; shared by draft defaults and (later) create/detail so the shape stays stable.</summary>
public record InvoiceItemDto(
    Guid? Id,
    string Name,
    decimal Amount,
    InvoiceItemType Type,
    Guid? ContractServiceId,
    ServiceCalculationMethod? CalculationMethod,
    decimal? Price,
    decimal? HelperValue,
    decimal? OldHelperValue);

/// <summary>Default values for the "create invoice" form (spec 7.2).</summary>
public record InvoiceDraftDto(
    Guid ContractId,
    Guid RoomId,
    Guid PropertyId,
    DateOnly BillingPeriodStart,
    DateOnly BillingPeriodEnd,
    DateOnly DueDate,
    decimal TotalAmount,
    IReadOnlyList<InvoiceItemDto> InvoiceItems);
