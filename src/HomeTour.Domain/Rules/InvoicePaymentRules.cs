using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Rules;

/// <summary>Result of applying a payment to an invoice (spec 7.4).</summary>
public readonly record struct InvoicePaymentResult(
    decimal PaidAmount, decimal RemainingAmount, decimal CarriedOverAmount, InvoiceStatus Status);

/// <summary>Pure invoice payment rules; "today" is always passed in.</summary>
public static class InvoicePaymentRules
{
    public static InvoicePaymentResult CalculateInvoicePayment(
        decimal paidAmount, decimal remainingAmount, decimal amount, bool isCarryOver,
        DateOnly dueDate, DateOnly today)
    {
        var paid = Money.RoundMoney(paidAmount + amount);
        var remaining = Math.Max(0m, Money.RoundMoney(remainingAmount - amount));

        if (remaining > 0 && isCarryOver)
            return new(paid, 0m, remaining, InvoiceStatus.PAID);

        return new(paid, remaining, 0m, ResolveInvoiceStatus(remaining, paid, dueDate, today));
    }

    public static InvoiceStatus ResolveInvoiceStatus(
        decimal remainingAmount, decimal paidAmount, DateOnly dueDate, DateOnly today)
    {
        if (remainingAmount <= 0) return InvoiceStatus.PAID;
        if (paidAmount > 0) return InvoiceStatus.PARTIALLY_PAID;
        if (today > dueDate) return InvoiceStatus.OVERDUE;
        return InvoiceStatus.PENDING;
    }
}
