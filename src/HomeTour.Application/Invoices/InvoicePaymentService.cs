using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Contracts;
using HomeTour.Application.Jobs;
using HomeTour.Domain.Common;
using HomeTour.Domain.Constants;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Invoices;

public class InvoicePaymentService(
    IAppDbContext db,
    IPropertyAccessGuard guard,
    IClock clock,
    MeterReadingWriter meters,
    PreInvoiceContractMover mover,
    IStatusSyncService statusSync) : IInvoicePaymentService
{
    public async Task<InvoiceCreatedDto> RecordPaymentAsync(RecordPaymentRequest request, CancellationToken ct = default)
    {
        await using var tx = await db.BeginTransactionAsync(ct);
        var outcome = await ApplyPaymentAsync(request, ct);
        await tx.CommitAsync(ct);
        return outcome.Invoice;
    }

    public async Task<InvoicePaymentOutcome> ApplyPaymentAsync(RecordPaymentRequest request, CancellationToken ct = default)
    {
        var today = clock.Today;

        // Unlocked, untracked peek at status and contract so a status change between this read and the lock is detectable.
        var seen = await db.Invoices.AsNoTracking().Where(i => i.Id == request.Id)
            .Select(i => new { i.Status, i.ContractId }).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Hóa đơn không tồn tại");

        // Lock order: contract, invoice, room (re-locking a contract the caller already holds is harmless).
        var contract = await db.LockByIdAsync<Contract>(seen.ContractId, ct)
            ?? throw new NotFoundException("Hợp đồng không tồn tại");
        var invoice = await db.LockByIdAsync<Invoice>(request.Id, ct)
            ?? throw new NotFoundException("Hóa đơn không tồn tại");
        await guard.EnsurePropertyAccessAsync(invoice.PropertyId, ct);

        if (invoice.Status == InvoiceStatus.PAID) throw new BusinessException("Hóa đơn đã được thanh toán");
        if (invoice.Status == InvoiceStatus.CANCELLED) throw new BusinessException("Hóa đơn đã bị hủy");
        if (invoice.Status != seen.Status)
            throw new BusinessException("Trạng thái hóa đơn đã thay đổi, vui lòng thử lại");

        var amount = Money.RoundMoney(request.PaidAmount);
        if (amount < 0 || (amount == 0 && !request.IsCarryOver))
            throw new BusinessException("Số tiền thanh toán phải lớn hơn 0");
        if (amount > invoice.RemainingAmount)
            throw new BusinessException("Số tiền thanh toán vượt quá số tiền cần thanh toán");

        var items = await db.InvoiceItems.Where(i => i.InvoiceId == invoice.Id).ToListAsync(ct);

        // DRAFT is published to PENDING in the same transaction; meter readings are written back like confirm does.
        if (invoice.Status == InvoiceStatus.DRAFT)
        {
            invoice.Status = InvoiceStatus.PENDING;
            await meters.WriteAsync(items, ct);
        }

        var result = InvoicePaymentRules.CalculateInvoicePayment(
            invoice.PaidAmount, invoice.RemainingAmount, amount, request.IsCarryOver, invoice.DueDate, today);
        invoice.PaidAmount = result.PaidAmount;
        invoice.RemainingAmount = result.RemainingAmount;
        invoice.CarriedOverAmount = result.CarriedOverAmount;
        invoice.Status = result.Status;

        if (amount > 0)
        {
            db.Payments.Add(new Payment
            {
                Id = Guid.NewGuid(),
                InvoiceId = invoice.Id,
                PropertyId = invoice.PropertyId,
                PaymentDate = today,
                Amount = amount,
                Type = PaymentType.IN,
                PaymentMethod = string.IsNullOrWhiteSpace(request.PaymentMethod) ? "CASH" : request.PaymentMethod.Trim(),
                Notes = request.Notes,
            });
        }

        // The previous invoice's debt was rolled into this one, so it is settled.
        if (invoice.PreInvoiceId is { } preId)
        {
            var prev = await db.Invoices.FirstOrDefaultAsync(i => i.Id == preId, ct);
            if (prev is not null && StatusGroups.DEBT_INVOICE_STATUSES.Contains(prev.Status))
            {
                prev.Status = InvoiceStatus.PAID;
                prev.RemainingAmount = 0m;
            }
        }

        var moved = false;
        if (invoice.Status == InvoiceStatus.PAID)
            moved = await mover.MoveAsync(contract, ct);

        await db.SaveChangesAsync(ct);

        // Rule 5 right after the payment (spec 8.4): an EXPIRED contract whose debt is now cleared ends immediately.
        if (contract.Status == ContractStatus.EXPIRED)
            await statusSync.SettleExpiredContractAsync(contract.Id, ct);

        return new InvoicePaymentOutcome(ToDto(invoice, items), invoice.Status == InvoiceStatus.PAID, moved);
    }

    private static InvoiceCreatedDto ToDto(Invoice invoice, IEnumerable<InvoiceItem> items) =>
        new(invoice.Id, invoice.Code, invoice.ContractId, invoice.RoomId, invoice.PropertyId,
            invoice.Status, invoice.BillingPeriodStart, invoice.BillingPeriodEnd, invoice.DueDate,
            invoice.TotalAmount, invoice.PaidAmount, invoice.RemainingAmount, invoice.PreInvoiceId, invoice.Notes,
            items.Select(i => new InvoiceItemDto(i.Id, i.Name, i.Amount, i.Type, i.ContractServiceId,
                i.CalculationMethod, null, i.HelperValue, i.OldHelperValue)).ToList());
}
