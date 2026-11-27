using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Rules;

/// <summary>Pure decision helpers for the daily status job (spec 8.4); "today" is always passed in.</summary>
public static class StatusSyncRules
{
    /// <summary>Rule 1: only PENDING invoices strictly past their due date become OVERDUE.</summary>
    public static bool ShouldMarkOverdue(InvoiceStatus status, DateOnly dueDate, DateOnly today)
        => status == InvoiceStatus.PENDING && dueDate < today;

    /// <summary>Rules 4/5: ENDED when no unpaid invoice remains, otherwise EXPIRED.</summary>
    public static ContractStatus ResolveContractEndStatus(bool hasUnpaidInvoice)
        => hasUnpaidInvoice ? ContractStatus.EXPIRED : ContractStatus.ENDED;

    /// <summary>Room status after an ENDED transition; delegates to the shared release rule (spec 6.5).</summary>
    public static RoomStatus ResolveRoomAfterEnd(
        DateOnly startDate, DateOnly today, bool hasOtherActiveContract, RoomStatus currentRoomStatus)
        => ContractRules.ResolveRoomAfterRelease(startDate, today, hasOtherActiveContract, currentRoomStatus);
}
