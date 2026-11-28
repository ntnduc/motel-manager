using HomeTour.Application.Rooms;
using HomeTour.Domain.Constants;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using HomeTour.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Infrastructure.Queries;

/// <summary>
/// Three queries regardless of the number of rooms (rooms, relevant contracts, relevant invoices); the per-room
/// picks are done in memory. Ownership comes from the global query filters.
/// </summary>
public class RoomSignalQuery(AppDbContext db) : IRoomSignalQuery
{
    private static readonly ContractStatus[] PendingStatuses =
        [ContractStatus.DRAFT, ContractStatus.PENDING_START, ContractStatus.WAITING_PAYMENT_INVOICE];

    private static readonly ContractStatus[] SignalContractStatuses =
        [.. PendingStatuses, ContractStatus.ACTIVE, ContractStatus.EXPIRED];

    private static readonly InvoiceStatus[] UnpaidStatuses =
        [InvoiceStatus.DRAFT, InvoiceStatus.PENDING, InvoiceStatus.PARTIALLY_PAID, InvoiceStatus.OVERDUE];

    // Actionable invoice priority: OVERDUE > PARTIALLY_PAID > PENDING > DRAFT.
    private static int ActionablePriority(InvoiceStatus s) => s switch
    {
        InvoiceStatus.OVERDUE => 0,
        InvoiceStatus.PARTIALLY_PAID => 1,
        InvoiceStatus.PENDING => 2,
        _ => 3,
    };

    public async Task<IReadOnlyDictionary<Guid, RoomSignal>> GetAsync(
        IReadOnlyCollection<Guid> roomIds, DateOnly today, CancellationToken ct = default)
    {
        if (roomIds.Count == 0) return new Dictionary<Guid, RoomSignal>();
        var ids = roomIds.Distinct().ToList();
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);

        var rooms = await db.Rooms.AsNoTracking()
            .Where(r => ids.Contains(r.Id))
            .Select(r => new { r.Id, r.Status })
            .ToListAsync(ct);

        var contracts = await db.Contracts.AsNoTracking()
            .Where(c => ids.Contains(c.RoomId) && SignalContractStatuses.Contains(c.Status))
            .Select(c => new { c.Id, c.RoomId, c.Status, c.StartDate, c.EndDate, c.PaymentDueDay, c.CreatedAt })
            .ToListAsync(ct);

        // Unpaid invoices (actionable / overdue / pre-invoice) plus any non-cancelled one overlapping this month.
        var invoices = await db.Invoices.AsNoTracking()
            .Where(i => ids.Contains(i.RoomId) && i.Status != InvoiceStatus.CANCELLED
                && (UnpaidStatuses.Contains(i.Status)
                    || (i.BillingPeriodStart <= monthEnd && i.BillingPeriodEnd >= monthStart)))
            .Select(i => new
            {
                i.Id, i.RoomId, i.ContractId, i.Status, i.DueDate, i.BillingPeriodStart, i.BillingPeriodEnd,
                i.CreatedAt,
            })
            .ToListAsync(ct);

        var contractsByRoom = contracts.ToLookup(c => c.RoomId);
        var invoicesByRoom = invoices.ToLookup(i => i.RoomId);
        var result = new Dictionary<Guid, RoomSignal>(rooms.Count);

        foreach (var room in rooms)
        {
            var roomContracts = contractsByRoom[room.Id].OrderByDescending(c => c.CreatedAt).ToList();
            var roomInvoices = invoicesByRoom[room.Id].ToList();

            var active = roomContracts.FirstOrDefault(c => c.Status == ContractStatus.ACTIVE);
            var pending = roomContracts.FirstOrDefault(c => PendingStatuses.Contains(c.Status));
            var awaiting = roomContracts.FirstOrDefault(c => c.Status == ContractStatus.WAITING_PAYMENT_INVOICE);
            var expired = roomContracts.FirstOrDefault(c => c.Status == ContractStatus.EXPIRED);

            var unpaid = roomInvoices.Where(i => UnpaidStatuses.Contains(i.Status)).ToList();
            var awaitingInvoice = awaiting is null ? null : unpaid
                .Where(i => i.ContractId == awaiting.Id)
                .OrderBy(i => i.CreatedAt)
                .FirstOrDefault();
            var actionable = unpaid
                .OrderBy(i => ActionablePriority(i.Status))
                .ThenByDescending(i => i.DueDate)
                .FirstOrDefault();

            var hasAvailableSlot = StatusGroups.RENTABLE_ROOM_STATUSES.Contains(room.Status)
                && !roomContracts.Any(c => c.EndDate == null
                    && StatusGroups.SLOT_BLOCKING_CONTRACT_STATUSES.Contains(c.Status));

            result[room.Id] = new RoomSignal(
                room.Id,
                room.Status,
                active is null ? null : new SignalContract(active.Id, active.StartDate, active.PaymentDueDay),
                pending?.Id,
                awaiting?.Id,
                awaitingInvoice is null ? null
                    : new SignalInvoice(awaitingInvoice.Id, awaitingInvoice.ContractId, awaitingInvoice.Status,
                        awaitingInvoice.DueDate),
                expired?.Id,
                actionable is null ? null
                    : new SignalInvoice(actionable.Id, actionable.ContractId, actionable.Status, actionable.DueDate),
                roomInvoices.Count(i => i.Status != InvoiceStatus.DRAFT && i.Status != InvoiceStatus.PAID
                    && i.DueDate < today),
                roomInvoices.Any(i => i.BillingPeriodStart <= monthEnd && i.BillingPeriodEnd >= monthStart),
                hasAvailableSlot);
        }

        return result;
    }
}
