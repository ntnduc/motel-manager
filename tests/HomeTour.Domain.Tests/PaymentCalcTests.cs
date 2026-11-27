using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;

namespace HomeTour.Domain.Tests;

public class PaymentCalcTests
{
    private static readonly DateOnly Today = new(2026, 5, 10);
    private static readonly DateOnly Due = new(2026, 5, 20);

    [Fact]
    public void Partial_payment_is_partially_paid()
    {
        var r = InvoicePaymentRules.CalculateInvoicePayment(0m, 1_000_000m, 400_000m, false, Due, Today);
        r.PaidAmount.Should().Be(400_000m);
        r.RemainingAmount.Should().Be(600_000m);
        r.CarriedOverAmount.Should().Be(0m);
        r.Status.Should().Be(InvoiceStatus.PARTIALLY_PAID);
    }

    [Fact]
    public void Full_payment_is_paid()
    {
        var r = InvoicePaymentRules.CalculateInvoicePayment(400_000m, 600_000m, 600_000m, false, Due, Today);
        r.PaidAmount.Should().Be(1_000_000m);
        r.RemainingAmount.Should().Be(0m);
        r.Status.Should().Be(InvoiceStatus.PAID);
    }

    [Fact]
    public void Carry_over_with_remaining_marks_paid_and_carries_balance()
    {
        var r = InvoicePaymentRules.CalculateInvoicePayment(0m, 1_000_000m, 300_000m, true, Due, Today);
        r.PaidAmount.Should().Be(300_000m);
        r.RemainingAmount.Should().Be(0m);
        r.CarriedOverAmount.Should().Be(700_000m);
        r.Status.Should().Be(InvoiceStatus.PAID);
    }

    [Fact]
    public void Carry_over_with_zero_amount_carries_whole_balance()
    {
        var r = InvoicePaymentRules.CalculateInvoicePayment(0m, 1_000_000m, 0m, true, Due, Today);
        r.PaidAmount.Should().Be(0m);
        r.RemainingAmount.Should().Be(0m);
        r.CarriedOverAmount.Should().Be(1_000_000m);
        r.Status.Should().Be(InvoiceStatus.PAID);
    }

    [Fact]
    public void Carry_over_with_full_amount_carries_nothing()
    {
        var r = InvoicePaymentRules.CalculateInvoicePayment(0m, 500_000m, 500_000m, true, Due, Today);
        r.CarriedOverAmount.Should().Be(0m);
        r.Status.Should().Be(InvoiceStatus.PAID);
    }

    [Fact]
    public void Overpayment_clamps_remaining_to_zero()
    {
        var r = InvoicePaymentRules.CalculateInvoicePayment(0m, 100m, 150m, false, Due, Today);
        r.RemainingAmount.Should().Be(0m);
        r.Status.Should().Be(InvoiceStatus.PAID);
    }
}
