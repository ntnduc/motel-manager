using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;

namespace HomeTour.Domain.Tests;

public class RoomActionEngineTests
{
    private static readonly DateOnly Today = new(2026, 5, 10);
    private static readonly Guid RoomId = Guid.NewGuid();

    private static RoomSignal Empty(RoomStatus status = RoomStatus.AVAILABLE, bool slot = false) =>
        new(RoomId, status, null, null, null, null, null, null, 0, false, slot);

    private static SignalContract Active(int dueDay = 5, DateOnly? start = null) =>
        new(Guid.NewGuid(), start ?? new DateOnly(2026, 1, 1), dueDay);

    private static SignalInvoice Invoice(InvoiceStatus status, Guid? contractId = null) =>
        new(Guid.NewGuid(), contractId ?? Guid.NewGuid(), status, Today);

    private static RoomActionType[] Types(RoomActionResult r) => r.Actions.Select(a => a.Type).ToArray();

    [Fact]
    public void Empty_room_without_slot_has_no_actions()
    {
        var r = RoomActionEngine.Evaluate(Empty(), Today);

        r.Actions.Should().BeEmpty();
        r.PendingTaskCount.Should().Be(0);
        r.HasOverdueAlert.Should().BeFalse();
        r.OverdueAlertMessage.Should().BeNull();
        r.TopAction.Should().BeNull();
    }

    [Fact]
    public void Available_slot_gives_non_urgent_create_contract()
    {
        var r = RoomActionEngine.Evaluate(Empty(slot: true), Today);

        r.Actions.Should().ContainSingle();
        var a = r.Actions[0];
        a.Type.Should().Be(RoomActionType.CREATE_CONTRACT);
        a.Label.Should().Be("Tạo hợp đồng");
        a.Priority.Should().Be(60);
        a.IsUrgent.Should().BeFalse();
        a.Payload.RoomId.Should().Be(RoomId);
        r.PendingTaskCount.Should().Be(0);
        r.TopAction.Should().Be(a);
    }

    [Fact]
    public void Active_contract_with_current_invoice_gives_view_and_terminate()
    {
        var active = Active();
        var s = Empty(RoomStatus.OCCUPIED) with { ActiveContract = active, CurrentPeriodInvoiceExists = true };

        var r = RoomActionEngine.Evaluate(s, Today);

        Types(r).Should().Equal(RoomActionType.VIEW_CONTRACT, RoomActionType.TERMINATE_CONTRACT);
        r.Actions.Select(a => a.Label).Should().Equal("Xem hợp đồng", "Thanh lý hợp đồng");
        r.Actions.Select(a => a.Priority).Should().Equal(70, 80);
        r.Actions.Should().OnlyContain(a => !a.IsUrgent && a.Payload.ContractId == active.Id);
        r.PendingTaskCount.Should().Be(0);
    }

    [Fact]
    public void Create_invoice_on_creation_day_is_warning()
    {
        var active = Active(dueDay: 10);
        var r = RoomActionEngine.Evaluate(Empty(RoomStatus.OCCUPIED) with { ActiveContract = active }, Today);

        var a = r.Actions[0];
        a.Type.Should().Be(RoomActionType.CREATE_INVOICE);
        a.Label.Should().Be("Tạo hóa đơn");
        a.Priority.Should().Be(20);
        a.IsUrgent.Should().BeTrue();
        a.Severity.Should().Be(RoomActionSeverity.Warning);
        a.Payload.ContractId.Should().Be(active.Id);
        r.PendingTaskCount.Should().Be(1);
        r.HasOverdueAlert.Should().BeTrue();
        r.OverdueAlertMessage.Should().Be("Chưa tạo hóa đơn kỳ này");
    }

    [Fact]
    public void Create_invoice_after_creation_day_is_overdue()
    {
        var r = RoomActionEngine.Evaluate(Empty(RoomStatus.OCCUPIED) with { ActiveContract = Active(dueDay: 5) }, Today);

        r.Actions[0].Type.Should().Be(RoomActionType.CREATE_INVOICE);
        r.Actions[0].Severity.Should().Be(RoomActionSeverity.Overdue);
    }

    [Fact]
    public void No_create_invoice_before_creation_day_or_when_invoice_exists_or_not_started()
    {
        var before = Empty(RoomStatus.OCCUPIED) with { ActiveContract = Active(dueDay: 11) };
        var exists = Empty(RoomStatus.OCCUPIED) with { ActiveContract = Active(), CurrentPeriodInvoiceExists = true };
        var notStarted = Empty(RoomStatus.OCCUPIED) with { ActiveContract = Active(start: Today.AddDays(1)) };

        foreach (var s in new[] { before, exists, notStarted })
        {
            var r = RoomActionEngine.Evaluate(s, Today);
            Types(r).Should().NotContain(RoomActionType.CREATE_INVOICE);
            r.HasOverdueAlert.Should().BeFalse();
        }
    }

    [Theory]
    [InlineData(31, 2026, 2, 28, true)]   // clamped to Feb 28: due on the last day
    [InlineData(31, 2026, 2, 27, false)]
    [InlineData(0, 2026, 2, 1, true)]     // clamped up to day 1
    [InlineData(30, 2026, 4, 30, true)]
    public void Creation_day_is_clamped_to_month_length(int dueDay, int y, int m, int d, bool expected)
    {
        var today = new DateOnly(y, m, d);
        var s = Empty(RoomStatus.OCCUPIED) with { ActiveContract = Active(dueDay, new DateOnly(2026, 1, 1)) };

        var r = RoomActionEngine.Evaluate(s, today);

        Types(r).Contains(RoomActionType.CREATE_INVOICE).Should().Be(expected);
    }

    [Fact]
    public void Creation_day_helper()
    {
        RoomActionEngine.CreationDay(31, new DateOnly(2024, 2, 1)).Should().Be(29);
        RoomActionEngine.CreationDay(-3, Today).Should().Be(1);
        RoomActionEngine.CreationDay(15, Today).Should().Be(15);
    }

    [Theory]
    [InlineData(InvoiceStatus.OVERDUE, "overdue")]
    [InlineData(InvoiceStatus.PARTIALLY_PAID, null)]
    [InlineData(InvoiceStatus.PENDING, null)]
    [InlineData(InvoiceStatus.DRAFT, null)]
    public void Actionable_invoice_gives_invoice_payment(InvoiceStatus status, string? severity)
    {
        var active = Active();
        var inv = Invoice(status, active.Id);
        var s = Empty(RoomStatus.OCCUPIED) with
        {
            ActiveContract = active, ActionableInvoice = inv, CurrentPeriodInvoiceExists = true,
        };

        var r = RoomActionEngine.Evaluate(s, Today);

        var a = r.Actions[0];
        a.Type.Should().Be(RoomActionType.INVOICE_PAYMENT);
        a.Label.Should().Be("Xử lý hóa đơn");
        a.Priority.Should().Be(10);
        a.IsUrgent.Should().BeTrue();
        a.Severity.Should().Be(severity);
        a.Payload.Should().Be(new RoomActionPayload(RoomId, active.Id, inv.Id, status));
    }

    [Fact]
    public void Awaiting_payment_without_active_contract_is_the_only_action()
    {
        var contractId = Guid.NewGuid();
        var pre = Invoice(InvoiceStatus.DRAFT, contractId);
        var s = Empty(RoomStatus.PENDING_DEPOSIT, slot: true) with
        {
            PendingContractId = contractId, AwaitingPaymentContractId = contractId, AwaitingPaymentInvoice = pre,
            ActionableInvoice = Invoice(InvoiceStatus.OVERDUE), ExpiredContractId = Guid.NewGuid(),
        };

        var r = RoomActionEngine.Evaluate(s, Today);

        r.Actions.Should().ContainSingle();
        var a = r.Actions[0];
        a.Type.Should().Be(RoomActionType.CONFIRM_PAYMENT);
        a.Label.Should().Be("Xác nhận thanh toán");
        a.Priority.Should().Be(40);
        a.IsUrgent.Should().BeTrue();
        a.Payload.Should().Be(new RoomActionPayload(RoomId, contractId, pre.Id, InvoiceStatus.DRAFT));
        r.PendingTaskCount.Should().Be(1);
    }

    [Fact]
    public void Awaiting_pre_invoice_is_not_an_invoice_payment_and_pending_contract_equal_to_awaiting_is_skipped()
    {
        var active = Active();
        var awaitingId = Guid.NewGuid();
        var pre = Invoice(InvoiceStatus.DRAFT, awaitingId);
        var s = Empty(RoomStatus.OCCUPIED) with
        {
            ActiveContract = active, CurrentPeriodInvoiceExists = true, PendingContractId = awaitingId,
            AwaitingPaymentContractId = awaitingId, AwaitingPaymentInvoice = pre, ActionableInvoice = pre,
        };

        var r = RoomActionEngine.Evaluate(s, Today);

        Types(r).Should().Equal(RoomActionType.CONFIRM_PAYMENT, RoomActionType.VIEW_CONTRACT,
            RoomActionType.TERMINATE_CONTRACT);
    }

    [Fact]
    public void Pending_contract_gives_confirm_contract()
    {
        var pendingId = Guid.NewGuid();
        var r = RoomActionEngine.Evaluate(Empty() with { PendingContractId = pendingId }, Today);

        var a = r.Actions.Should().ContainSingle().Subject;
        a.Type.Should().Be(RoomActionType.CONFIRM_CONTRACT);
        a.Label.Should().Be("Xác nhận hợp đồng");
        a.Priority.Should().Be(30);
        a.IsUrgent.Should().BeTrue();
        a.Payload.ContractId.Should().Be(pendingId);
    }

    [Fact]
    public void Expired_contract_gives_renew()
    {
        var expiredId = Guid.NewGuid();
        var r = RoomActionEngine.Evaluate(Empty() with { ExpiredContractId = expiredId }, Today);

        var a = r.Actions.Should().ContainSingle().Subject;
        a.Type.Should().Be(RoomActionType.RENEW_CONTRACT);
        a.Label.Should().Be("Gia hạn hợp đồng");
        a.Priority.Should().Be(50);
        a.IsUrgent.Should().BeTrue();
        a.Payload.ContractId.Should().Be(expiredId);
    }

    [Fact]
    public void All_actions_sorted_by_priority_with_counts_and_overdue_message()
    {
        var active = Active(dueDay: 1);
        var s = new RoomSignal(RoomId, RoomStatus.OCCUPIED, active, Guid.NewGuid(), Guid.NewGuid(),
            Invoice(InvoiceStatus.DRAFT), Guid.NewGuid(), Invoice(InvoiceStatus.OVERDUE), 2, false, true);

        var r = RoomActionEngine.Evaluate(s, Today);

        r.Actions.Select(a => a.Priority).Should().Equal(10, 20, 30, 40, 50, 60, 70, 80);
        r.PendingTaskCount.Should().Be(5);
        r.HasOverdueAlert.Should().BeTrue();
        r.OverdueAlertMessage.Should().Be("Hóa đơn quá hạn thanh toán");
        r.TopAction!.Type.Should().Be(RoomActionType.INVOICE_PAYMENT);
    }

    [Fact]
    public void Overdue_count_alone_raises_alert()
    {
        var r = RoomActionEngine.Evaluate(Empty() with { OverdueInvoiceCount = 1 }, Today);

        r.HasOverdueAlert.Should().BeTrue();
        r.OverdueAlertMessage.Should().Be("Hóa đơn quá hạn thanh toán");
    }
}
