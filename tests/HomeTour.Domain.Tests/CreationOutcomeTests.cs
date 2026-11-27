using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;

namespace HomeTour.Domain.Tests;

public class CreationOutcomeTests
{
    private static readonly DateOnly Today = new(2026, 5, 10);

    [Fact]
    public void Pre_invoice_started_waits_payment_and_room_pending_deposit()
        => ContractRules.ResolveCreationOutcome(true, Today, Today)
            .Should().Be(new ContractOutcome(ContractStatus.WAITING_PAYMENT_INVOICE, RoomStatus.PENDING_DEPOSIT));

    [Fact]
    public void Pre_invoice_future_waits_payment_and_room_untouched()
        => ContractRules.ResolveCreationOutcome(true, Today.AddDays(1), Today)
            .Should().Be(new ContractOutcome(ContractStatus.WAITING_PAYMENT_INVOICE, null));

    [Fact]
    public void No_invoice_started_is_active_and_room_occupied()
        => ContractRules.ResolveCreationOutcome(false, Today.AddDays(-3), Today)
            .Should().Be(new ContractOutcome(ContractStatus.ACTIVE, RoomStatus.OCCUPIED));

    [Fact]
    public void No_invoice_future_is_pending_start_and_room_untouched()
        => ContractRules.ResolveCreationOutcome(false, Today.AddDays(1), Today)
            .Should().Be(new ContractOutcome(ContractStatus.PENDING_START, null));

    [Fact]
    public void After_pre_invoice_started_is_active_and_room_occupied()
        => ContractRules.ResolveAfterPreInvoice(Today, Today)
            .Should().Be(new ContractOutcome(ContractStatus.ACTIVE, RoomStatus.OCCUPIED));

    [Fact]
    public void After_pre_invoice_future_is_pending_start()
        => ContractRules.ResolveAfterPreInvoice(Today.AddDays(1), Today)
            .Should().Be(new ContractOutcome(ContractStatus.PENDING_START, null));
}
