using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;

namespace HomeTour.Application.Homepage;

public record HomepagePropertyRef(Guid Id, string Name);

public record HomepagePeriod(int Month, int Year);

public record HomepageRoomStats(
    int Total, int Occupied, int Available, int Maintenance, int PendingDeposit, int Unavailable,
    decimal OccupancyRate);

public record HomepageRevenue(decimal Expected, decimal Collected, decimal Outstanding, decimal CollectionRate);

public record HomepageSummaryDto(
    IReadOnlyList<HomepagePropertyRef> Properties,
    HomepagePeriod Period,
    HomepageRoomStats Rooms,
    int TenantsCount,
    HomepageRevenue Revenue,
    int OverdueInvoiceCount,
    int ExpiringContractCount);

public record RoomFeedItemDto(
    Guid RoomId,
    string RoomName,
    Guid PropertyId,
    string PropertyName,
    RoomStatus Status,
    decimal RentAmount,
    string? TenantName,
    RoomAction? TopAction,
    int PendingTaskCount,
    bool HasOverdueAlert);

public static class HomepageAlertType
{
    public const string InvoiceOverdue = "INVOICE_OVERDUE";
    public const string InvoiceDueSoon = "INVOICE_DUE_SOON";
    public const string ContractExpiring = "CONTRACT_EXPIRING";
    public const string ContractPending = "CONTRACT_PENDING";
}

public static class HomepageAlertSeverity
{
    public const string Critical = "critical";
    public const string Warning = "warning";
    public const string Info = "info";
}

public record HomepageAlertTarget(Guid? InvoiceId, Guid? ContractId);

public record HomepageAlertDto(
    string Id,
    string Type,
    string Severity,
    string Title,
    string Message,
    Guid RoomId,
    string RoomName,
    string PropertyName,
    decimal? Amount,
    DateOnly? Date,
    HomepageAlertTarget Target);

/// <summary>Merged alerts; <c>Total</c> is the sum of all group counts (before <c>limit</c>).</summary>
public record HomepageAlertsDto(IReadOnlyList<HomepageAlertDto> Items, int Total, IReadOnlyDictionary<string, int> Counts);
