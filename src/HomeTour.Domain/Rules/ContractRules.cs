using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Rules;

/// <summary>Result of a contract status decision: the new contract status and the new room status (null = room untouched).</summary>
public readonly record struct ContractOutcome(ContractStatus ContractStatus, RoomStatus? RoomStatus);

/// <summary>Pure contract rules; "today" is always passed in.</summary>
public static class ContractRules
{
    /// <summary>Creation outcome (spec 6.1 step 6).</summary>
    public static ContractOutcome ResolveCreationOutcome(bool preInvoiceRequired, DateOnly startDate, DateOnly today)
    {
        var started = startDate <= today;
        if (preInvoiceRequired)
            return new(ContractStatus.WAITING_PAYMENT_INVOICE, started ? RoomStatus.PENDING_DEPOSIT : null);
        return started
            ? new(ContractStatus.ACTIVE, RoomStatus.OCCUPIED)
            : new(ContractStatus.PENDING_START, null);
    }

    /// <summary>Where the contract moves once its pre-invoice is paid or cancelled (spec 6.2).</summary>
    public static ContractOutcome ResolveAfterPreInvoice(DateOnly startDate, DateOnly today)
        => startDate <= today
            ? new(ContractStatus.ACTIVE, RoomStatus.OCCUPIED)
            : new(ContractStatus.PENDING_START, null);

    /// <summary>
    /// Room release rule (spec 6.5): AVAILABLE only if the contract has started, no other ACTIVE contract is on the room
    /// and the room is OCCUPIED or PENDING_DEPOSIT; otherwise the current status is returned unchanged.
    /// </summary>
    public static RoomStatus ResolveRoomAfterRelease(
        DateOnly startDate, DateOnly today, bool hasOtherActiveContract, RoomStatus currentRoomStatus)
    {
        var started = startDate <= today;
        var releasable = currentRoomStatus is RoomStatus.OCCUPIED or RoomStatus.PENDING_DEPOSIT;
        return started && !hasOtherActiveContract && releasable ? RoomStatus.AVAILABLE : currentRoomStatus;
    }
}
