using HomeTour.Application.Abstractions;
using HomeTour.Application.Rooms;
using HomeTour.Domain.Constants;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Homepage;

/// <summary>Homepage widgets (spec 8.2); ownership comes from the global query filters.</summary>
public class HomepageService(
    IAppDbContext db, IPropertyAccessGuard guard, IRoomSignalQuery signals, IClock clock) : IHomepageService
{
    public const int DefaultFeedLimit = 10;
    public const int DefaultAlertLimit = 8;

    private static readonly InvoiceStatus[] RevenueExcluded = [InvoiceStatus.DRAFT, InvoiceStatus.CANCELLED];

    public async Task<HomepageSummaryDto> GetSummaryAsync(Guid? propertyId, CancellationToken ct = default)
    {
        if (propertyId is not null) await guard.EnsurePropertyAccessAsync(propertyId.Value, ct);
        var today = clock.Today;
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var nextMonth = monthStart.AddMonths(1);

        var properties = await db.Properties.AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => new HomepagePropertyRef(p.Id, p.Name))
            .ToListAsync(ct);

        var roomStatuses = await ByProperty(db.Rooms.AsNoTracking(), propertyId)
            .Select(r => r.Status)
            .ToListAsync(ct);
        var rooms = RoomStats(roomStatuses);

        var tenantsCount = await db.ContractClients.AsNoTracking()
            .Where(cc => cc.IsActiveInContract && cc.Contract.Status == ContractStatus.ACTIVE
                && (propertyId == null || cc.PropertyId == propertyId))
            .Select(cc => cc.ClientId)
            .Distinct()
            .CountAsync(ct);

        var revenueRows = await ByProperty(db.Invoices.AsNoTracking(), propertyId)
            .Where(i => i.BillingPeriodStart >= monthStart && i.BillingPeriodStart < nextMonth
                && !RevenueExcluded.Contains(i.Status))
            .Select(i => new { i.TotalAmount, i.PaidAmount, i.RemainingAmount })
            .ToListAsync(ct);
        var expected = revenueRows.Sum(x => x.TotalAmount);
        var collected = revenueRows.Sum(x => x.PaidAmount);
        var revenue = new HomepageRevenue(expected, collected, revenueRows.Sum(x => x.RemainingAmount),
            Math.Min(100m, Percent(collected, expected)));

        var debt = StatusGroups.DEBT_INVOICE_STATUSES.ToList();
        var overdueInvoiceCount = await ByProperty(db.Invoices.AsNoTracking(), propertyId)
            .CountAsync(i => i.Status == InvoiceStatus.OVERDUE || (debt.Contains(i.Status) && i.DueDate < today), ct);

        var expiringUntil = today.AddDays(BusinessConstants.CONTRACT_EXPIRING_DAYS);
        var expiringContractCount = await ByProperty(db.Contracts.AsNoTracking(), propertyId)
            .CountAsync(c => c.Status == ContractStatus.ACTIVE && c.EndDate != null
                && c.EndDate >= today && c.EndDate <= expiringUntil, ct);

        return new HomepageSummaryDto(properties, new HomepagePeriod(today.Month, today.Year), rooms, tenantsCount,
            revenue, overdueInvoiceCount, expiringContractCount);
    }

    public async Task<IReadOnlyList<RoomFeedItemDto>> GetRoomFeedAsync(
        Guid? propertyId, int? limit, CancellationToken ct = default)
    {
        if (propertyId is not null) await guard.EnsurePropertyAccessAsync(propertyId.Value, ct);
        var today = clock.Today;

        var rooms = await ByProperty(db.Rooms.AsNoTracking(), propertyId)
            .Select(r => new { r.Id, r.Name, r.PropertyId, PropertyName = r.Property.Name, r.Status, r.RentAmount })
            .ToListAsync(ct);
        var roomIds = rooms.Select(r => r.Id).ToList();
        var signalMap = await signals.GetAsync(roomIds, today, ct);

        // Primary active tenant per room (latest ACTIVE contract wins).
        var tenants = (await db.ContractClients.AsNoTracking()
                .Where(cc => cc.IsLandlordClient && cc.IsActiveInContract
                    && cc.Contract.Status == ContractStatus.ACTIVE && roomIds.Contains(cc.Contract.RoomId))
                .Select(cc => new { cc.Contract.RoomId, cc.Name, cc.Contract.CreatedAt })
                .ToListAsync(ct))
            .GroupBy(x => x.RoomId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CreatedAt).First().Name);

        return rooms
            .Select(r =>
            {
                var actions = signalMap.TryGetValue(r.Id, out var s) ? RoomActionEngine.Evaluate(s, today) : null;
                return new RoomFeedItemDto(r.Id, r.Name, r.PropertyId, r.PropertyName, r.Status, r.RentAmount,
                    tenants.GetValueOrDefault(r.Id), actions?.TopAction, actions?.PendingTaskCount ?? 0,
                    actions?.HasOverdueAlert ?? false);
            })
            .OrderByDescending(x => x.HasOverdueAlert)
            .ThenByDescending(x => x.PendingTaskCount)
            .ThenBy(x => x.PropertyName)
            .ThenBy(x => x.RoomName)
            .Take(limit is > 0 ? limit.Value : DefaultFeedLimit)
            .ToList();
    }

    public async Task<HomepageAlertsDto> GetAlertsAsync(Guid? propertyId, int? limit, CancellationToken ct = default)
    {
        if (propertyId is not null) await guard.EnsurePropertyAccessAsync(propertyId.Value, ct);
        var today = clock.Today;
        var dueSoonUntil = today.AddDays(BusinessConstants.DATE_ALERT_THRESHOLD);
        var expiringUntil = today.AddDays(BusinessConstants.CONTRACT_EXPIRING_DAYS);
        var debt = StatusGroups.DEBT_INVOICE_STATUSES.ToList();

        var invoices = await ByProperty(db.Invoices.AsNoTracking(), propertyId)
            .Where(i => debt.Contains(i.Status) && (i.Status == InvoiceStatus.OVERDUE || i.DueDate <= dueSoonUntil))
            .Select(i => new
            {
                i.Id, i.Status, i.DueDate, i.RemainingAmount, i.RoomId, RoomName = i.Room.Name,
                PropertyName = i.Property.Name,
            })
            .ToListAsync(ct);

        var pendingStatuses = new[] { ContractStatus.PENDING_START, ContractStatus.WAITING_PAYMENT_INVOICE };
        var contracts = await ByProperty(db.Contracts.AsNoTracking(), propertyId)
            .Where(c => pendingStatuses.Contains(c.Status)
                || (c.Status == ContractStatus.ACTIVE && c.EndDate != null
                    && c.EndDate >= today && c.EndDate <= expiringUntil))
            .Select(c => new
            {
                c.Id, c.Status, c.StartDate, c.EndDate, c.RentAmountAgreed, c.RoomId, RoomName = c.Room.Name,
                PropertyName = c.Property.Name,
            })
            .ToListAsync(ct);

        var alerts = new List<HomepageAlertDto>();
        foreach (var i in invoices)
        {
            var target = new HomepageAlertTarget(i.Id, null);
            if (i.Status == InvoiceStatus.OVERDUE || i.DueDate < today)
            {
                var days = today.DayNumber - i.DueDate.DayNumber;
                alerts.Add(new HomepageAlertDto($"{HomepageAlertType.InvoiceOverdue}:{i.Id}",
                    HomepageAlertType.InvoiceOverdue, HomepageAlertSeverity.Critical, "Hóa đơn quá hạn",
                    days > 0 ? $"Quá hạn {days} ngày" : "Đến hạn hôm nay",
                    i.RoomId, i.RoomName, i.PropertyName, i.RemainingAmount, i.DueDate, target));
            }
            else
            {
                var days = i.DueDate.DayNumber - today.DayNumber;
                alerts.Add(new HomepageAlertDto($"{HomepageAlertType.InvoiceDueSoon}:{i.Id}",
                    HomepageAlertType.InvoiceDueSoon, HomepageAlertSeverity.Warning, "Hóa đơn sắp đến hạn",
                    days > 0 ? $"Còn {days} ngày" : "Đến hạn hôm nay",
                    i.RoomId, i.RoomName, i.PropertyName, i.RemainingAmount, i.DueDate, target));
            }
        }

        foreach (var c in contracts)
        {
            var target = new HomepageAlertTarget(null, c.Id);
            if (c.Status == ContractStatus.ACTIVE)
            {
                var days = c.EndDate!.Value.DayNumber - today.DayNumber;
                alerts.Add(new HomepageAlertDto($"{HomepageAlertType.ContractExpiring}:{c.Id}",
                    HomepageAlertType.ContractExpiring, HomepageAlertSeverity.Warning, "Hợp đồng sắp hết hạn",
                    days > 0 ? $"Còn {days} ngày" : "Hết hạn hôm nay",
                    c.RoomId, c.RoomName, c.PropertyName, c.RentAmountAgreed, c.EndDate, target));
            }
            else
            {
                alerts.Add(new HomepageAlertDto($"{HomepageAlertType.ContractPending}:{c.Id}",
                    HomepageAlertType.ContractPending, HomepageAlertSeverity.Info, "Hợp đồng chờ xác nhận",
                    c.Status == ContractStatus.PENDING_START
                        ? "Chờ bắt đầu hợp đồng"
                        : "Chờ thanh toán hóa đơn đầu tiên",
                    c.RoomId, c.RoomName, c.PropertyName, c.RentAmountAgreed, c.StartDate, target));
            }
        }

        var counts = new Dictionary<string, int>
        {
            [HomepageAlertType.InvoiceOverdue] = alerts.Count(a => a.Type == HomepageAlertType.InvoiceOverdue),
            [HomepageAlertType.InvoiceDueSoon] = alerts.Count(a => a.Type == HomepageAlertType.InvoiceDueSoon),
            [HomepageAlertType.ContractExpiring] = alerts.Count(a => a.Type == HomepageAlertType.ContractExpiring),
            [HomepageAlertType.ContractPending] = alerts.Count(a => a.Type == HomepageAlertType.ContractPending),
        };

        var items = alerts
            .OrderBy(a => SeverityRank(a.Severity))
            .ThenBy(a => a.Date)
            .ThenBy(a => a.Id, StringComparer.Ordinal)
            .Take(limit is > 0 ? limit.Value : DefaultAlertLimit)
            .ToList();
        return new HomepageAlertsDto(items, counts.Values.Sum(), counts);
    }

    public static HomepageRoomStats RoomStats(IReadOnlyCollection<RoomStatus> statuses)
    {
        var occupied = statuses.Count(s => s == RoomStatus.OCCUPIED);
        return new HomepageRoomStats(
            statuses.Count,
            occupied,
            statuses.Count(s => s == RoomStatus.AVAILABLE),
            statuses.Count(s => s == RoomStatus.MAINTENANCE),
            statuses.Count(s => s == RoomStatus.PENDING_DEPOSIT),
            statuses.Count(s => s == RoomStatus.UNAVAILABLE),
            Percent(occupied, statuses.Count));
    }

    /// <summary>part / whole as a percentage with 1 decimal; 0 when whole is 0.</summary>
    public static decimal Percent(decimal part, decimal whole)
        => whole <= 0 ? 0 : Math.Round(part / whole * 100m, 1, MidpointRounding.AwayFromZero);

    private static int SeverityRank(string severity) => severity switch
    {
        HomepageAlertSeverity.Critical => 0,
        HomepageAlertSeverity.Warning => 1,
        _ => 2,
    };

    private static IQueryable<Room> ByProperty(IQueryable<Room> q, Guid? propertyId)
        => propertyId is null ? q : q.Where(x => x.PropertyId == propertyId);

    private static IQueryable<Invoice> ByProperty(IQueryable<Invoice> q, Guid? propertyId)
        => propertyId is null ? q : q.Where(x => x.PropertyId == propertyId);

    private static IQueryable<Contract> ByProperty(IQueryable<Contract> q, Guid? propertyId)
        => propertyId is null ? q : q.Where(x => x.PropertyId == propertyId);
}
