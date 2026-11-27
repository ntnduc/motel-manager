using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Contracts;

/// <summary>
/// Moves a WAITING_PAYMENT_INVOICE contract once its first invoice is settled (spec 6.2).
/// Stages changes only: the caller owns the transaction and the save. Lock order is contract, invoice, room.
/// </summary>
public class PreInvoiceContractMover(IAppDbContext db, IClock clock, IContractChangeLogWriter changeLogs)
{
    /// <summary>Returns false (no-op) when the contract is not waiting for its first payment.</summary>
    public async Task<bool> MoveAsync(Contract lockedContract, CancellationToken ct = default)
    {
        if (lockedContract.Status != ContractStatus.WAITING_PAYMENT_INVOICE) return false;

        var room = await db.LockByIdAsync<Room>(lockedContract.RoomId, ct)
                   ?? throw new NotFoundException("Phòng không tồn tại");
        var outcome = ContractRules.ResolveAfterPreInvoice(lockedContract.StartDate, clock.Today);
        if (outcome.ContractStatus == ContractStatus.ACTIVE)
        {
            var otherActive = await db.Contracts.AnyAsync(
                c => c.RoomId == room.Id && c.Id != lockedContract.Id && c.Status == ContractStatus.ACTIVE, ct);
            if (otherActive)
                throw new BusinessException("Không thể kích hoạt hợp đồng vì đã có hợp đồng đang hoạt động cho phòng này");
        }

        var oldStatus = ContractTransitions.Apply(lockedContract, room, outcome);
        changeLogs.Write(lockedContract, ChangeType.STATUS_CHANGE, "Xác nhận thanh toán hóa đơn đầu tiên",
            ChangeActor.USER, oldStatus: oldStatus, newStatus: lockedContract.Status);
        return true;
    }
}
