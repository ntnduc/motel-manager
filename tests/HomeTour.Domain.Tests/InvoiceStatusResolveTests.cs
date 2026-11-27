using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;

namespace HomeTour.Domain.Tests;

public class InvoiceStatusResolveTests
{
    private static readonly DateOnly Today = new(2026, 5, 10);

    [Theory]
    [InlineData(0, 1000)]
    [InlineData(-5, 1000)]
    public void Nothing_remaining_is_paid(decimal remaining, decimal paid)
    {
        InvoicePaymentRules.ResolveInvoiceStatus(remaining, paid, Today.AddDays(-3), Today)
            .Should().Be(InvoiceStatus.PAID);
    }

    [Fact]
    public void Remaining_with_payment_is_partially_paid_even_when_late()
    {
        InvoicePaymentRules.ResolveInvoiceStatus(500m, 500m, Today.AddDays(-3), Today)
            .Should().Be(InvoiceStatus.PARTIALLY_PAID);
    }

    [Fact]
    public void Unpaid_past_due_is_overdue()
    {
        InvoicePaymentRules.ResolveInvoiceStatus(500m, 0m, Today.AddDays(-1), Today)
            .Should().Be(InvoiceStatus.OVERDUE);
    }

    [Fact]
    public void Unpaid_due_today_is_pending()
    {
        InvoicePaymentRules.ResolveInvoiceStatus(500m, 0m, Today, Today).Should().Be(InvoiceStatus.PENDING);
    }

    [Fact]
    public void Unpaid_before_due_is_pending()
    {
        InvoicePaymentRules.ResolveInvoiceStatus(500m, 0m, Today.AddDays(5), Today).Should().Be(InvoiceStatus.PENDING);
    }
}
