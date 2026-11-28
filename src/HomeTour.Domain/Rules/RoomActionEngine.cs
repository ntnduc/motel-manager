using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Rules;

public enum RoomActionType
{
    INVOICE_PAYMENT,
    CREATE_INVOICE,
    CONFIRM_CONTRACT,
    CONFIRM_PAYMENT,
    RENEW_CONTRACT,
    CREATE_CONTRACT,
    VIEW_CONTRACT,
    TERMINATE_CONTRACT,
}

public static class RoomActionSeverity
{
    public const string Overdue = "overdue";
    public const string Warning = "warning";
}

public record SignalContract(Guid Id, DateOnly StartDate, int PaymentDueDay);

public record SignalInvoice(Guid Id, Guid ContractId, InvoiceStatus Status, DateOnly DueDate);

/// <summary>Per-room input of the action engine (spec 8.1 Signal), built by the room signal query.</summary>
public record RoomSignal(
    Guid RoomId,
    RoomStatus RoomStatus,
    SignalContract? ActiveContract,
    Guid? PendingContractId,
    Guid? AwaitingPaymentContractId,
    SignalInvoice? AwaitingPaymentInvoice,
    Guid? ExpiredContractId,
    SignalInvoice? ActionableInvoice,
    int OverdueInvoiceCount,
    bool CurrentPeriodInvoiceExists,
    bool HasAvailableSlot);

public record RoomActionPayload(Guid RoomId, Guid? ContractId = null, Guid? InvoiceId = null,
    InvoiceStatus? InvoiceStatus = null);

public record RoomAction(
    RoomActionType Type, string Label, int Priority, bool IsUrgent, string? Severity, RoomActionPayload Payload);

public record RoomActionResult(
    IReadOnlyList<RoomAction> Actions, int PendingTaskCount, bool HasOverdueAlert, string? OverdueAlertMessage)
{
    /// <summary>First urgent action, else the first one (spec 8.2 room-feed topAction).</summary>
    public RoomAction? TopAction => Actions.FirstOrDefault(a => a.IsUrgent) ?? Actions.FirstOrDefault();
}

/// <summary>Pure room action engine (spec 8.1); "today" is always passed in.</summary>
public static class RoomActionEngine
{
    public const string OverdueInvoiceMessage = "Hóa đơn quá hạn thanh toán";
    public const string MissingInvoiceMessage = "Chưa tạo hóa đơn kỳ này";

    /// <summary>Day of the month the periodic invoice should be created: paymentDueDay clamped to [1, month length].</summary>
    public static int CreationDay(int paymentDueDay, DateOnly today)
        => Math.Min(Math.Max(paymentDueDay, 1), DateTime.DaysInMonth(today.Year, today.Month));

    public static RoomActionResult Evaluate(RoomSignal s, DateOnly today)
    {
        var actions = new List<RoomAction>();
        var roomId = s.RoomId;
        var createInvoiceDue = false;

        if (s.AwaitingPaymentContractId is { } awaitingId)
        {
            var confirm = new RoomAction(RoomActionType.CONFIRM_PAYMENT, "Xác nhận thanh toán", 40, true, null,
                new RoomActionPayload(roomId, awaitingId, s.AwaitingPaymentInvoice?.Id, s.AwaitingPaymentInvoice?.Status));
            // Without an active contract the first payment is the only thing to do on the room.
            if (s.ActiveContract is null)
                return Build([confirm], s.OverdueInvoiceCount, false);
            actions.Add(confirm);
        }

        if (s.ActionableInvoice is { } inv && inv.Id != s.AwaitingPaymentInvoice?.Id)
            actions.Add(new RoomAction(RoomActionType.INVOICE_PAYMENT, "Xử lý hóa đơn", 10, true,
                inv.Status == InvoiceStatus.OVERDUE ? RoomActionSeverity.Overdue : null,
                new RoomActionPayload(roomId, inv.ContractId, inv.Id, inv.Status)));

        if (s.ActiveContract is { } active && active.StartDate <= today && !s.CurrentPeriodInvoiceExists)
        {
            var day = CreationDay(active.PaymentDueDay, today);
            if (today.Day >= day)
            {
                createInvoiceDue = true;
                actions.Add(new RoomAction(RoomActionType.CREATE_INVOICE, "Tạo hóa đơn", 20, true,
                    today.Day > day ? RoomActionSeverity.Overdue : RoomActionSeverity.Warning,
                    new RoomActionPayload(roomId, active.Id)));
            }
        }

        if (s.PendingContractId is { } pendingId && pendingId != s.AwaitingPaymentContractId)
            actions.Add(new RoomAction(RoomActionType.CONFIRM_CONTRACT, "Xác nhận hợp đồng", 30, true, null,
                new RoomActionPayload(roomId, pendingId)));

        if (s.ExpiredContractId is { } expiredId)
            actions.Add(new RoomAction(RoomActionType.RENEW_CONTRACT, "Gia hạn hợp đồng", 50, true, null,
                new RoomActionPayload(roomId, expiredId)));

        if (s.HasAvailableSlot)
            actions.Add(new RoomAction(RoomActionType.CREATE_CONTRACT, "Tạo hợp đồng", 60, false, null,
                new RoomActionPayload(roomId)));

        if (s.ActiveContract is { } current)
        {
            actions.Add(new RoomAction(RoomActionType.VIEW_CONTRACT, "Xem hợp đồng", 70, false, null,
                new RoomActionPayload(roomId, current.Id)));
            actions.Add(new RoomAction(RoomActionType.TERMINATE_CONTRACT, "Thanh lý hợp đồng", 80, false, null,
                new RoomActionPayload(roomId, current.Id)));
        }

        return Build(actions, s.OverdueInvoiceCount, createInvoiceDue);
    }

    private static RoomActionResult Build(List<RoomAction> actions, int overdueInvoiceCount, bool createInvoiceDue)
    {
        var sorted = actions.OrderBy(a => a.Priority).ToList();
        var message = overdueInvoiceCount > 0 ? OverdueInvoiceMessage
            : createInvoiceDue ? MissingInvoiceMessage
            : null;
        return new RoomActionResult(sorted, sorted.Count(a => a.IsUrgent), message is not null, message);
    }
}
