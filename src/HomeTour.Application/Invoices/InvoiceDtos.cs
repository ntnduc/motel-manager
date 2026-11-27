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

/// <summary>
/// Create periodic invoice input (spec 7.2). Item amounts for SERVICE_FEE lines are ignored and recomputed;
/// client-sent carried-debt lines are dropped (the server adds them).
/// </summary>
public record CreateInvoiceRequest(
    Guid ContractId,
    Guid RoomId,
    Guid PropertyId,
    DateOnly BillingPeriodStart,
    DateOnly BillingPeriodEnd,
    DateOnly DueDate,
    IReadOnlyList<InvoiceItemDto> InvoiceItems,
    string? Notes = null,
    bool IsPassPreInvoice = false,
    bool SaveAsDraft = false);

/// <summary>One edited line: SERVICE_FEE lines take HelperValue, other lines take Amount.</summary>
public record UpdateInvoiceItemInput(Guid Id, decimal? Amount = null, decimal? HelperValue = null);

public record UpdateInvoiceItemsRequest(Guid Id, IReadOnlyList<UpdateInvoiceItemInput> InvoiceItems);

public record CancelInvoiceRequest(Guid Id, string? Reason);

public record InvoiceCreatedDto(
    Guid Id,
    string Code,
    Guid ContractId,
    Guid RoomId,
    Guid PropertyId,
    InvoiceStatus Status,
    DateOnly BillingPeriodStart,
    DateOnly BillingPeriodEnd,
    DateOnly DueDate,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    Guid? PreInvoiceId,
    string? Notes,
    IReadOnlyList<InvoiceItemDto> InvoiceItems);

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
