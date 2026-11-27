using HomeTour.Domain.Enums;

namespace HomeTour.Application.Invoices;

/// <summary>Record payment input (spec 7.4). PaymentMethod defaults to CASH.</summary>
public record RecordPaymentRequest(
    Guid Id,
    decimal PaidAmount,
    bool IsCarryOver = false,
    string? PaymentMethod = null,
    string? Notes = null);

/// <summary>Outcome of applying a payment; IsPaid tells callers (e.g. contract confirm-payment) whether the invoice ended PAID.</summary>
public record InvoicePaymentOutcome(InvoiceCreatedDto Invoice, bool IsPaid, bool ContractMoved);

public interface IInvoicePaymentService
{
    /// <summary>Endpoint entry: wraps <see cref="ApplyPaymentAsync"/> in its own transaction.</summary>
    Task<InvoiceCreatedDto> RecordPaymentAsync(RecordPaymentRequest request, CancellationToken ct = default);

    /// <summary>
    /// Applies a payment inside a caller-owned transaction: locks the invoice, saves changes but never
    /// opens or commits a transaction.
    /// </summary>
    Task<InvoicePaymentOutcome> ApplyPaymentAsync(RecordPaymentRequest request, CancellationToken ct = default);
}
