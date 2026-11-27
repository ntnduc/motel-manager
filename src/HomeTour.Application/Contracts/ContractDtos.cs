using HomeTour.Domain.Enums;

namespace HomeTour.Application.Contracts;

public class ContractClientInput
{
    public string FullName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? IdCardNumber { get; set; }
    /// <summary>True for the primary tenant.</summary>
    public bool IsLandlordClient { get; set; }
    /// <summary>Null = contract start date.</summary>
    public DateOnly? MoveInDate { get; set; }
}

public class ContractServiceInput
{
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public ServiceCalculationMethod CalculationMethod { get; set; }
    public bool IsEnabled { get; set; } = true;
    public decimal? HelperValue { get; set; }
    public string? Notes { get; set; }
}

public class CreateContractRequest
{
    public Guid PropertyId { get; set; }
    public Guid RoomId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public decimal RentAmountAgreed { get; set; }
    public decimal? DepositAmountPaid { get; set; }
    /// <summary>Null = number of tenants supplied.</summary>
    public int? PartnerClientCount { get; set; }
    public int PaymentDueDay { get; set; }
    public string? ContractScanURL { get; set; }
    public string? Notes { get; set; }
    /// <summary>Null = true.</summary>
    public bool? IsPrepaidRoom { get; set; }
    public bool CarryDebtToNextInvoice { get; set; }
    public List<ContractClientInput> ContractClient { get; set; } = [];
    public List<ContractServiceInput> ContractServices { get; set; } = [];
}

public class RenewContractRequest
{
    public DateOnly? NewEndDate { get; set; }
    /// <summary>Null = keep the old rent.</summary>
    public decimal? RentAmountAgreed { get; set; }
}

public class ActivateContractRequest
{
    public string? Reason { get; set; }
}

/// <summary>Spec 6.2 confirm-payment input; PaidAmount defaults to the remaining amount, PaymentMethod to CASH.</summary>
public class ConfirmContractPaymentRequest
{
    public decimal? PaidAmount { get; set; }
    public bool IsCarryOver { get; set; }
    public string? PaymentMethod { get; set; }
    public string? Notes { get; set; }
}

public class CancelPreInvoiceRequest
{
    public string Reason { get; set; } = string.Empty;
}

public class DeactivateContractRequest
{
    public string Reason { get; set; } = string.Empty;
    /// <summary>TERMINATED_EARLY (default) or ENDED.</summary>
    public ContractStatus? Status { get; set; }
    /// <summary>Optional; sets the contract's endDate.</summary>
    public DateOnly? TerminationDate { get; set; }
}

public record ContractClientDto(
    Guid Id, Guid ClientId, string Name, string PhoneNumber, bool IsLandlordClient,
    DateOnly? MoveInDate, DateOnly? MoveOutDate, bool IsActiveInContract);

public record ContractServiceDto(
    Guid Id, string Name, decimal Price, ServiceCalculationMethod CalculationMethod, bool IsEnabled,
    decimal? HelperValue, string? Notes);

public record ContractInvoiceDto(
    Guid Id, string Code, InvoiceStatus Status, DateOnly BillingPeriodStart, DateOnly BillingPeriodEnd,
    DateOnly DueDate, decimal TotalAmount, decimal PaidAmount, decimal RemainingAmount);

/// <summary>Contract detail; PreInvoiceId is only set by the create response.</summary>
public record ContractDetailDto(
    Guid Id, Guid PropertyId, string Code, Guid RoomId, string RoomName, int PartnerClientCount,
    DateOnly StartDate, DateOnly? EndDate, decimal RentAmountAgreed, decimal DepositAmountPaid, int PaymentDueDay,
    string? ContractScanURL, bool IsPrepaidRoom, ContractStatus Status, string? Notes, bool CarryDebtToNextInvoice,
    IReadOnlyList<ContractClientDto> Clients, IReadOnlyList<ContractServiceDto> Services,
    IReadOnlyList<ContractInvoiceDto> Invoices, Guid? PreInvoiceId);

/// <summary>PUT /api/contract body. Null fields are left unchanged; an empty string clears notes/scan URL.</summary>
public class UpdateContractRequest
{
    public Guid Id { get; set; }
    public string? Notes { get; set; }
    public string? ContractScanURL { get; set; }
    public decimal? RentAmountAgreed { get; set; }
    public decimal? DepositAmountPaid { get; set; }
    public int? PaymentDueDay { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}

public record ContractListItemDto(
    Guid Id, Guid PropertyId, string Code, Guid RoomId, string RoomName, ContractStatus Status,
    DateOnly StartDate, DateOnly? EndDate, decimal RentAmountAgreed, decimal DepositAmountPaid,
    string? PrimaryTenantName, DateTime CreatedAt);

public record ContractChangeDetailDto(Guid Id, string Field, string? OldValue, string? NewValue);

public record ContractChangeLogDto(
    Guid Id, ChangeType ChangeType, string ChangeReason, string? Metadata, ChangeActor Actor, DateTime CreatedAt,
    IReadOnlyList<ContractChangeDetailDto> Details);
