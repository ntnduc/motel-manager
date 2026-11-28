using System.Text.Json;
using HomeTour.Application.Abstractions;
using HomeTour.Application.Contracts;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HomeTour.Application.Jobs;

/// <summary>
/// Daily status job (spec 8.4). Runs without a current user, so every query uses IgnoreQueryFilters and filters by
/// ownerId explicitly when provided. Each entity is handled in its own transaction under a row lock, and its
/// condition is re-checked after locking so a second run changes nothing.
/// </summary>
public class StatusSyncService(
    IAppDbContext db,
    IClock clock,
    IContractChangeLogWriter changeLogs,
    ILogger<StatusSyncService> log) : IStatusSyncService
{
    public const string JobName = "ContractInvoiceStatusJob";

    // "Unpaid" for the job includes DRAFT (spec 8.4), unlike StatusGroups.DEBT_INVOICE_STATUSES.
    private static readonly InvoiceStatus[] UnpaidStatuses =
        [InvoiceStatus.DRAFT, InvoiceStatus.PENDING, InvoiceStatus.PARTIALLY_PAID, InvoiceStatus.OVERDUE];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<StatusSyncResult> RunAsync(Guid? ownerId, DateOnly today, CancellationToken ct = default)
    {
        var startedAt = clock.Now;
        var r = new StatusSyncResult();
        string? error = null;
        try
        {
            r.InvoicesOverdue = await MarkOverdueInvoices(ownerId, today, r, ct);
            r.ContractsActivated = await ActivateStartedContracts(ownerId, today, r, ct);
            r.RoomsPendingDeposit = await HoldRoomsForWaitingContracts(ownerId, today, r, ct);
            (r.ContractsEnded, r.ContractsExpired) = await CloseFinishedContracts(ownerId, today, r, ct);
            r.ExpiredSettled = await SettleExpiredContracts(ownerId, today, r, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            error = ex.Message;
            log.LogError(ex, "Status sync failed");
        }

        db.ClearTracked();
        db.JobRuns.Add(new JobRun
        {
            Id = Guid.NewGuid(),
            JobName = JobName,
            StartedAt = startedAt,
            FinishedAt = clock.Now,
            Status = error is null ? "SUCCESS" : "FAILED",
            Summary = JsonSerializer.Serialize(r, JsonOptions),
            Error = error,
        });
        await db.SaveChangesAsync(ct);
        return r;
    }

    public async Task<JobRunDto?> GetLastRunAsync(CancellationToken ct = default)
    {
        var run = await db.JobRuns.AsNoTracking()
            .Where(j => j.JobName == JobName)
            .OrderByDescending(j => j.StartedAt)
            .FirstOrDefaultAsync(ct);
        if (run is null) return null;

        JsonElement? summary = null;
        if (!string.IsNullOrWhiteSpace(run.Summary))
        {
            using var doc = JsonDocument.Parse(run.Summary);
            summary = doc.RootElement.Clone();
        }
        return new JobRunDto(run.Id, run.JobName, run.StartedAt, run.FinishedAt, run.Status, summary, run.Error);
    }

    // Rule 1: PENDING invoices past their due date become OVERDUE.
    private async Task<int> MarkOverdueInvoices(Guid? ownerId, DateOnly today, StatusSyncResult r, CancellationToken ct)
    {
        var ids = await db.Invoices.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.Status == InvoiceStatus.PENDING && i.DueDate < today)
            .Where(i => ownerId == null || db.Properties.IgnoreQueryFilters().Any(p => p.Id == i.PropertyId && p.OwnerId == ownerId))
            .Select(i => i.Id).ToListAsync(ct);

        var count = 0;
        foreach (var id in ids)
        {
            if (await TryAsync(r, $"invoice {id} overdue", async () =>
                {
                    var invoice = await db.LockByIdAsync<Invoice>(id, true, ct);
                    if (invoice is null || !StatusSyncRules.ShouldMarkOverdue(invoice.Status, invoice.DueDate, today))
                        return false;
                    invoice.Status = InvoiceStatus.OVERDUE;
                    await db.SaveChangesAsync(ct);
                    return true;
                }, ct)) count++;
        }
        return count;
    }

    // Rule 2: PENDING_START contracts whose start date has been reached become ACTIVE.
    private async Task<int> ActivateStartedContracts(Guid? ownerId, DateOnly today, StatusSyncResult r, CancellationToken ct)
    {
        var ids = await OwnedContracts(ownerId)
            .Where(c => c.Status == ContractStatus.PENDING_START && c.StartDate <= today)
            .Select(c => c.Id).ToListAsync(ct);

        var count = 0;
        foreach (var id in ids)
        {
            if (await TryAsync(r, $"contract {id} activation", async () =>
                {
                    var contract = await db.LockByIdAsync<Contract>(id, true, ct);
                    if (contract is null || contract.Status != ContractStatus.PENDING_START || contract.StartDate > today)
                        return false;
                    var room = await db.LockByIdAsync<Room>(contract.RoomId, true, ct);
                    if (room is null) return false;

                    var otherActive = await db.Contracts.IgnoreQueryFilters().AnyAsync(
                        c => c.RoomId == room.Id && c.Id != contract.Id && c.Status == ContractStatus.ACTIVE, ct);
                    if (otherActive)
                    {
                        log.LogWarning("Contract {ContractId} not activated: room {RoomId} already has an ACTIVE contract", contract.Id, room.Id);
                        r.Skipped++;
                        return false;
                    }

                    var oldStatus = ContractTransitions.Apply(contract, room, new ContractOutcome(ContractStatus.ACTIVE, RoomStatus.OCCUPIED));
                    changeLogs.Write(contract, ChangeType.STATUS_CHANGE, "Tự động kích hoạt khi đến ngày bắt đầu",
                        ChangeActor.SYSTEM, oldStatus: oldStatus, newStatus: contract.Status);
                    await db.SaveChangesAsync(ct);
                    return true;
                }, ct)) count++;
        }
        return count;
    }

    // Rule 3: started contracts still waiting for the pre-invoice payment hold their AVAILABLE room as PENDING_DEPOSIT.
    private async Task<int> HoldRoomsForWaitingContracts(Guid? ownerId, DateOnly today, StatusSyncResult r, CancellationToken ct)
    {
        var ids = await OwnedContracts(ownerId)
            .Where(c => c.Status == ContractStatus.WAITING_PAYMENT_INVOICE && c.StartDate <= today
                        && c.Room.Status == RoomStatus.AVAILABLE)
            .Select(c => c.Id).ToListAsync(ct);

        var count = 0;
        foreach (var id in ids)
        {
            if (await TryAsync(r, $"contract {id} room hold", async () =>
                {
                    var contract = await db.LockByIdAsync<Contract>(id, true, ct);
                    if (contract is null || contract.Status != ContractStatus.WAITING_PAYMENT_INVOICE || contract.StartDate > today)
                        return false;
                    var room = await db.LockByIdAsync<Room>(contract.RoomId, true, ct);
                    if (room is null || room.Status != RoomStatus.AVAILABLE) return false;
                    room.Status = RoomStatus.PENDING_DEPOSIT;
                    await db.SaveChangesAsync(ct);
                    return true;
                }, ct)) count++;
        }
        return count;
    }

    // Rule 4: ACTIVE contracts past their end date become ENDED (no unpaid invoice) or EXPIRED.
    private async Task<(int Ended, int Expired)> CloseFinishedContracts(Guid? ownerId, DateOnly today, StatusSyncResult r, CancellationToken ct)
    {
        var ids = await OwnedContracts(ownerId)
            .Where(c => c.Status == ContractStatus.ACTIVE && c.EndDate != null && c.EndDate < today)
            .Select(c => c.Id).ToListAsync(ct);

        int ended = 0, expired = 0;
        foreach (var id in ids)
        {
            ContractStatus? result = null;
            await TryAsync(r, $"contract {id} close", async () =>
            {
                var contract = await db.LockByIdAsync<Contract>(id, true, ct);
                if (contract is null || contract.Status != ContractStatus.ACTIVE
                    || contract.EndDate is not { } end || end >= today)
                    return false;

                var hasUnpaid = await HasUnpaidInvoice(contract.Id, ct);
                var target = StatusSyncRules.ResolveContractEndStatus(hasUnpaid);
                if (target == ContractStatus.ENDED)
                {
                    await EndContractAsync(contract, today, "Tự động kết thúc khi hết hạn hợp đồng", ct);
                }
                else
                {
                    // EXPIRED leaves the room unchanged (the landlord decides renew/terminate).
                    var old = contract.Status;
                    contract.Status = ContractStatus.EXPIRED;
                    changeLogs.Write(contract, ChangeType.STATUS_CHANGE, "Hết hạn hợp đồng nhưng còn công nợ",
                        ChangeActor.SYSTEM, oldStatus: old, newStatus: contract.Status);
                }
                await db.SaveChangesAsync(ct);
                result = target;
                return true;
            }, ct);

            if (result == ContractStatus.ENDED) ended++;
            else if (result == ContractStatus.EXPIRED) expired++;
        }
        return (ended, expired);
    }

    // Rule 5: EXPIRED contracts with no unpaid invoice left become ENDED.
    private async Task<int> SettleExpiredContracts(Guid? ownerId, DateOnly today, StatusSyncResult r, CancellationToken ct)
    {
        var ids = await OwnedContracts(ownerId)
            .Where(c => c.Status == ContractStatus.EXPIRED
                        && !db.Invoices.IgnoreQueryFilters().Any(i => i.ContractId == c.Id && UnpaidStatuses.Contains(i.Status)))
            .Select(c => c.Id).ToListAsync(ct);

        var count = 0;
        foreach (var id in ids)
        {
            if (await TryAsync(r, $"contract {id} settle", () => SettleExpiredContractAsync(id, today, ct), ct)) count++;
        }
        return count;
    }

    public Task<bool> SettleExpiredContractAsync(Guid contractId, CancellationToken ct = default) =>
        SettleExpiredContractAsync(contractId, clock.Today, ct);

    /// <summary>
    /// Settles one EXPIRED contract whose debt is cleared: locks it, re-checks, then ENDED + room release + SYSTEM change log.
    /// Runs inside the caller's transaction and saves changes but never begins or commits one. Returns false when nothing changed.
    /// </summary>
    private async Task<bool> SettleExpiredContractAsync(Guid contractId, DateOnly today, CancellationToken ct)
    {
        var contract = await db.LockByIdAsync<Contract>(contractId, true, ct);
        if (contract is null || contract.Status != ContractStatus.EXPIRED) return false;
        if (await HasUnpaidInvoice(contract.Id, ct)) return false;

        await EndContractAsync(contract, today, "Đã tất toán công nợ sau khi hết hạn", ct);
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Sets the contract ENDED, releases the room via the shared rule and writes the SYSTEM change log. Does not save.</summary>
    private async Task EndContractAsync(Contract contract, DateOnly today, string reason, CancellationToken ct)
    {
        var room = await db.LockByIdAsync<Room>(contract.RoomId, true, ct)
            ?? throw new InvalidOperationException($"Room {contract.RoomId} not found");
        var hasOtherActive = await db.Contracts.IgnoreQueryFilters().AnyAsync(
            c => c.RoomId == room.Id && c.Id != contract.Id && c.Status == ContractStatus.ACTIVE, ct);
        var roomStatus = StatusSyncRules.ResolveRoomAfterEnd(contract.StartDate, today, hasOtherActive, room.Status);

        var old = ContractTransitions.Apply(contract, room, new ContractOutcome(ContractStatus.ENDED, roomStatus));
        changeLogs.Write(contract, ChangeType.STATUS_CHANGE, reason, ChangeActor.SYSTEM,
            oldStatus: old, newStatus: contract.Status);
    }

    private Task<bool> HasUnpaidInvoice(Guid contractId, CancellationToken ct) =>
        db.Invoices.IgnoreQueryFilters()
            .AnyAsync(i => i.ContractId == contractId && UnpaidStatuses.Contains(i.Status), ct);

    private IQueryable<Contract> OwnedContracts(Guid? ownerId) =>
        db.Contracts.IgnoreQueryFilters().AsNoTracking()
            .Where(c => ownerId == null || db.Properties.IgnoreQueryFilters().Any(p => p.Id == c.PropertyId && p.OwnerId == ownerId));

    /// <summary>
    /// Runs one entity's work in its own transaction. Returns true when the work reports a change (committed);
    /// on error rolls back, logs, counts it as skipped and returns false.
    /// </summary>
    private async Task<bool> TryAsync(StatusSyncResult r, string what, Func<Task<bool>> work, CancellationToken ct)
    {
        try
        {
            await using var tx = await db.BeginTransactionAsync(ct);
            var changed = await work();
            if (changed) await tx.CommitAsync(ct);
            return changed;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Status sync skipped {What}", what);
            r.Skipped++;
            db.ClearTracked();
            return false;
        }
    }
}
