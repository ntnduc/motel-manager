using HomeTour.Application.Abstractions;
using HomeTour.Application.Homepage;
using HomeTour.Domain.Constants;
using HomeTour.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Reports;

/// <summary>Simple demo reports (spec 8.3); ownership comes from the global query filters.</summary>
public class ReportService(IAppDbContext db, IPropertyAccessGuard guard, IClock clock) : IReportService
{
    public const int RevenueMonths = 12;

    private static readonly InvoiceStatus[] RevenueExcluded = [InvoiceStatus.DRAFT, InvoiceStatus.CANCELLED];

    public async Task<IReadOnlyList<RevenueMonthDto>> GetRevenueAsync(Guid? propertyId, CancellationToken ct = default)
    {
        if (propertyId is not null) await guard.EnsurePropertyAccessAsync(propertyId.Value, ct);
        var today = clock.Today;
        var to = new DateOnly(today.Year, today.Month, 1).AddMonths(1);
        var from = to.AddMonths(-RevenueMonths);

        var rows = await db.Invoices.AsNoTracking()
            .Where(i => (propertyId == null || i.PropertyId == propertyId)
                && i.BillingPeriodStart >= from && i.BillingPeriodStart < to && !RevenueExcluded.Contains(i.Status))
            .Select(i => new { i.BillingPeriodStart, i.TotalAmount, i.PaidAmount, i.RemainingAmount })
            .ToListAsync(ct);
        var byMonth = rows.ToLookup(r => (r.BillingPeriodStart.Year, r.BillingPeriodStart.Month));

        return Enumerable.Range(0, RevenueMonths)
            .Select(n => from.AddMonths(n))
            .Select(m =>
            {
                var g = byMonth[(m.Year, m.Month)].ToList();
                return new RevenueMonthDto(m.Month, m.Year, g.Sum(x => x.TotalAmount), g.Sum(x => x.PaidAmount),
                    g.Sum(x => x.RemainingAmount));
            })
            .ToList();
    }

    public async Task<IReadOnlyList<OccupancyReportDto>> GetOccupancyAsync(
        Guid? propertyId, CancellationToken ct = default)
    {
        if (propertyId is not null) await guard.EnsurePropertyAccessAsync(propertyId.Value, ct);

        var properties = await db.Properties.AsNoTracking()
            .Where(p => propertyId == null || p.Id == propertyId)
            .OrderBy(p => p.Name)
            .Select(p => new { p.Id, p.Name })
            .ToListAsync(ct);
        var ids = properties.Select(p => p.Id).ToList();
        var rooms = (await db.Rooms.AsNoTracking()
                .Where(r => ids.Contains(r.PropertyId))
                .Select(r => new { r.PropertyId, r.Status })
                .ToListAsync(ct))
            .ToLookup(r => r.PropertyId, r => r.Status);

        return properties.Select(p =>
        {
            var s = HomepageService.RoomStats(rooms[p.Id].ToList());
            return new OccupancyReportDto(p.Id, p.Name, s.Total, s.Occupied, s.Available, s.Maintenance,
                s.PendingDeposit, s.Unavailable, s.OccupancyRate);
        }).ToList();
    }

    public async Task<IReadOnlyList<DebtReportItemDto>> GetDebtsAsync(Guid? propertyId, CancellationToken ct = default)
    {
        if (propertyId is not null) await guard.EnsurePropertyAccessAsync(propertyId.Value, ct);
        var today = clock.Today;
        var debt = StatusGroups.DEBT_INVOICE_STATUSES.ToList();

        var invoices = await db.Invoices.AsNoTracking()
            .Where(i => (propertyId == null || i.PropertyId == propertyId)
                && debt.Contains(i.Status) && i.RemainingAmount > 0)
            .Select(i => new
            {
                i.Id, i.Code, i.DueDate, i.RemainingAmount, i.RoomId, RoomName = i.Room.Name, i.PropertyId,
                PropertyName = i.Property.Name, i.ContractId, ContractCode = i.Contract.Code,
            })
            .ToListAsync(ct);

        var contractIds = invoices.Select(i => i.ContractId).Distinct().ToList();
        var tenants = (await db.ContractClients.AsNoTracking()
                .Where(cc => cc.IsLandlordClient && contractIds.Contains(cc.ContractId))
                .Select(cc => new { cc.ContractId, cc.Name })
                .ToListAsync(ct))
            .GroupBy(x => x.ContractId)
            .ToDictionary(g => g.Key, g => g.First().Name);

        return invoices
            .GroupBy(i => (i.RoomId, i.ContractId))
            .Select(g =>
            {
                var first = g.First();
                var lines = g
                    .OrderBy(i => i.DueDate)
                    .Select(i => new DebtInvoiceDto(i.Id, i.Code, i.DueDate, i.RemainingAmount,
                        Math.Max(0, today.DayNumber - i.DueDate.DayNumber)))
                    .ToList();
                var aging = new DebtAgingDto(
                    lines.Where(l => l.DaysOverdue <= 30).Sum(l => l.RemainingAmount),
                    lines.Where(l => l.DaysOverdue is > 30 and <= 60).Sum(l => l.RemainingAmount),
                    lines.Where(l => l.DaysOverdue > 60).Sum(l => l.RemainingAmount));
                return new DebtReportItemDto(first.RoomId, first.RoomName, first.PropertyId, first.PropertyName,
                    first.ContractId, first.ContractCode, tenants.GetValueOrDefault(first.ContractId),
                    lines.Sum(l => l.RemainingAmount), aging, lines);
            })
            .OrderByDescending(x => x.TotalOutstanding)
            .ThenBy(x => x.PropertyName)
            .ThenBy(x => x.RoomName)
            .ToList();
    }
}
