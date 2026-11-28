namespace HomeTour.Application.Reports;

public record RevenueMonthDto(int Month, int Year, decimal Expected, decimal Collected, decimal Outstanding);

public record OccupancyReportDto(
    Guid PropertyId, string PropertyName, int Total, int Occupied, int Available, int Maintenance,
    int PendingDeposit, int Unavailable, decimal OccupancyRate);

/// <summary>Outstanding amounts by days past due: 0–30, 31–60, over 60 (not yet due counts as 0).</summary>
public record DebtAgingDto(decimal Days0To30, decimal Days31To60, decimal Over60);

public record DebtInvoiceDto(Guid Id, string Code, DateOnly DueDate, decimal RemainingAmount, int DaysOverdue);

public record DebtReportItemDto(
    Guid RoomId,
    string RoomName,
    Guid PropertyId,
    string PropertyName,
    Guid ContractId,
    string ContractCode,
    string? TenantName,
    decimal TotalOutstanding,
    DebtAgingDto Aging,
    IReadOnlyList<DebtInvoiceDto> Invoices);
