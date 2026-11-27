using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Domain.Common;
using HomeTour.Domain.Constants;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Invoices;

/// <summary>Metadata JSON stored on special invoice lines.</summary>
public static class InvoiceMetadata
{
    public const string CarryOverDebtType = "CARRY_OVER_DEBT";

    public static string CarryOverDebt(Guid preInvoiceId) =>
        $"{{\"type\":\"{CarryOverDebtType}\",\"preInvoiceId\":\"{preInvoiceId}\"}}";
}

public class InvoiceService(
    IAppDbContext db,
    IPropertyAccessGuard guard,
    IClock clock,
    ICodeGenerator codes,
    MeterReadingWriter meters) : IInvoiceService
{
    public async Task<InvoiceDraftDto> GetDraftForContractAsync(Guid contractId, CancellationToken ct = default)
    {
        var contract = await db.Contracts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == contractId, ct)
            ?? throw new NotFoundException("Hợp đồng không tồn tại");
        await guard.EnsurePropertyAccessAsync(contract.PropertyId, ct);

        var today = clock.Today;
        var items = new List<InvoiceItemDto>
        {
            new(null, "Tiền phòng", Money.RoundMoney(contract.RentAmountAgreed), InvoiceItemType.ROOM_RENT,
                null, null, null, null, null),
        };

        var services = await db.ContractServices.AsNoTracking()
            .Where(x => x.ContractId == contractId && x.IsEnabled)
            .OrderBy(x => x.Name).ToListAsync(ct);
        foreach (var s in services)
        {
            // For meters HelperValue is the last reading: prefill both old and new so the amount starts at 0.
            var isMeter = s.CalculationMethod == ServiceCalculationMethod.PER_UNIT_SIMPLE;
            decimal? oldReading = isMeter ? s.HelperValue ?? 0m : null;
            var helper = isMeter ? oldReading : s.HelperValue;
            var amount = ServiceAmountCalculator.Calculate(s.CalculationMethod, s.Price, helper, oldReading);
            items.Add(new(null, s.Name, amount.IsValid ? amount.Amount : 0m, InvoiceItemType.SERVICE_FEE,
                s.Id, s.CalculationMethod, s.Price, helper, oldReading));
        }

        return new InvoiceDraftDto(
            contract.Id, contract.RoomId, contract.PropertyId,
            today, today.AddMonths(1), ResolveDueDate(today, contract.PaymentDueDay),
            Money.RoundMoney(items.Sum(i => i.Amount)), items);
    }

    public async Task<InvoiceCreatedDto> CreateAsync(CreateInvoiceRequest request, CancellationToken ct = default)
    {
        await guard.EnsurePropertyAccessAsync(request.PropertyId, ct);
        var today = clock.Today;

        await using var tx = await db.BeginTransactionAsync(ct);

        // Lock the contract so concurrent creates for the same contract are serialized.
        var contract = await db.LockByIdAsync<Contract>(request.ContractId, ct);
        if (contract is null || contract.RoomId != request.RoomId || contract.PropertyId != request.PropertyId)
            throw new BusinessException("Hợp đồng không tồn tại");
        if (contract.Status != ContractStatus.ACTIVE)
            throw new BusinessException("Hợp đồng không hoạt động");

        // One non-cancelled invoice per contract per billing month.
        var monthStart = new DateOnly(request.BillingPeriodStart.Year, request.BillingPeriodStart.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var duplicate = await db.Invoices.AnyAsync(i => i.ContractId == contract.Id
            && i.Status != InvoiceStatus.CANCELLED
            && i.BillingPeriodStart >= monthStart && i.BillingPeriodStart <= monthEnd, ct);
        if (duplicate) throw new BusinessException("Hợp đồng đã có hóa đơn cho kỳ này");

        var contractServices = await db.ContractServices.Where(s => s.ContractId == contract.Id).ToListAsync(ct);
        var activeTenants = await db.ContractClients.CountAsync(c => c.ContractId == contract.Id && c.IsActiveInContract, ct);

        var invoice = new Invoice
        {
            Id = Guid.NewGuid(),
            ContractId = contract.Id,
            RoomId = contract.RoomId,
            PropertyId = contract.PropertyId,
            BillingPeriodStart = request.BillingPeriodStart,
            BillingPeriodEnd = request.BillingPeriodEnd,
            DueDate = request.DueDate,
            Notes = request.Notes,
            Status = request.SaveAsDraft ? InvoiceStatus.DRAFT : InvoiceStatus.PENDING,
        };

        // Recompute every line server-side; client carried-debt lines are dropped.
        var items = new List<InvoiceItem>();
        foreach (var input in request.InvoiceItems.Where(i => !IsCarryOverLine(i)))
            items.Add(BuildItem(invoice, input, contractServices, activeTenants));

        // Debt carry-over (spec 7.2).
        if (!request.IsPassPreInvoice)
        {
            var prev = await db.Invoices
                .Where(i => i.ContractId == contract.Id && i.RoomId == contract.RoomId
                    && (i.Status == InvoiceStatus.PENDING || i.Status == InvoiceStatus.OVERDUE
                        || i.Status == InvoiceStatus.PARTIALLY_PAID || i.Status == InvoiceStatus.PAID))
                .OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.BillingPeriodStart)
                .FirstOrDefaultAsync(ct);
            if (prev is not null)
            {
                invoice.PreInvoiceId = prev.Id;
                decimal debt = 0m;
                if (prev.CarriedOverAmount > 0) debt = prev.CarriedOverAmount;
                else if (contract.CarryDebtToNextInvoice
                         && StatusGroups.DEBT_INVOICE_STATUSES.Contains(prev.Status) && prev.RemainingAmount > 0)
                    debt = prev.RemainingAmount;
                if (debt > 0)
                    items.Add(new InvoiceItem
                    {
                        Id = Guid.NewGuid(),
                        InvoiceId = invoice.Id,
                        PropertyId = contract.PropertyId,
                        Name = $"Nợ hóa đơn: {prev.Code}",
                        Amount = Money.RoundMoney(debt),
                        Type = InvoiceItemType.OTHER,
                        Metadata = InvoiceMetadata.CarryOverDebt(prev.Id),
                    });
            }
        }

        invoice.TotalAmount = Money.RoundMoney(items.Sum(i => i.Amount));
        invoice.PaidAmount = 0;
        invoice.RemainingAmount = invoice.TotalAmount;
        invoice.Code = await codes.NextAsync("INVOICE", contract.PropertyId, ct);

        db.Invoices.Add(invoice);
        db.InvoiceItems.AddRange(items);
        if (invoice.Status != InvoiceStatus.DRAFT) await meters.WriteAsync(items, ct);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ToDto(invoice, items);
    }

    private static bool IsCarryOverLine(InvoiceItemDto item) => item.Type == InvoiceItemType.OTHER
        && item.Name.StartsWith("Nợ hóa đơn:", StringComparison.Ordinal);

    private static InvoiceItem BuildItem(Invoice invoice, InvoiceItemDto input,
        List<Domain.Entities.ContractService> contractServices, int activeTenants)
    {
        var item = new InvoiceItem
        {
            Id = Guid.NewGuid(),
            InvoiceId = invoice.Id,
            PropertyId = invoice.PropertyId,
            Name = input.Name.Trim(),
            Type = input.Type,
        };

        if (input.Type != InvoiceItemType.SERVICE_FEE)
        {
            // No formula for these lines: the entered amount is the source of truth.
            item.Amount = Money.RoundMoney(input.Amount);
            return item;
        }

        var service = input.ContractServiceId is { } id ? contractServices.FirstOrDefault(s => s.Id == id) : null;
        if (service is null) throw new BusinessException("Dịch vụ không thuộc hợp đồng");

        item.Name = string.IsNullOrWhiteSpace(item.Name) ? service.Name : item.Name;
        ApplyServiceFee(item, service, input.HelperValue, activeTenants);
        return item;
    }

    /// <summary>
    /// Recomputes a SERVICE_FEE line. Price, method and old reading come from the server, never from the client.
    /// </summary>
    private static void ApplyServiceFee(InvoiceItem item, Domain.Entities.ContractService service,
        decimal? helperInput, int activeTenants)
    {
        var helper = helperInput;
        if (service.CalculationMethod == ServiceCalculationMethod.FIXED_PER_PERSON && helper is null)
            helper = activeTenants;
        var isMeter = service.CalculationMethod == ServiceCalculationMethod.PER_UNIT_SIMPLE;
        decimal? oldReading = isMeter ? service.HelperValue ?? 0m : null;

        var result = ServiceAmountCalculator.Calculate(service.CalculationMethod, service.Price, helper, oldReading);
        if (!result.IsValid) throw new BusinessException(result.Error!);

        item.Amount = result.Amount;
        item.ContractServiceId = service.Id;
        item.CalculationMethod = service.CalculationMethod;
        item.HelperValue = helper;
        item.OldHelperValue = oldReading;
    }

    private static bool IsCarryOverItem(InvoiceItem item) =>
        item.Metadata is not null && item.Metadata.Contains(InvoiceMetadata.CarryOverDebtType, StringComparison.Ordinal);

    public async Task<InvoiceCreatedDto> ConfirmAsync(Guid id, CancellationToken ct = default)
    {
        await using var tx = await db.BeginTransactionAsync(ct);
        var invoice = await db.LockByIdAsync<Invoice>(id, ct) ?? throw new NotFoundException("Hóa đơn không tồn tại");
        await guard.EnsurePropertyAccessAsync(invoice.PropertyId, ct);

        var items = await db.InvoiceItems.Where(i => i.InvoiceId == id).ToListAsync(ct);
        if (invoice.Status == InvoiceStatus.PENDING) return ToDto(invoice, items);
        if (invoice.Status != InvoiceStatus.DRAFT)
            throw new BusinessException("Chỉ hóa đơn ở trạng thái nháp mới có thể xác nhận");

        invoice.Status = InvoiceStatus.PENDING;
        await meters.WriteAsync(items, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToDto(invoice, items);
    }

    public async Task<InvoiceCreatedDto> UpdateItemsAsync(UpdateInvoiceItemsRequest request, CancellationToken ct = default)
    {
        await using var tx = await db.BeginTransactionAsync(ct);
        var invoice = await db.LockByIdAsync<Invoice>(request.Id, ct) ?? throw new NotFoundException("Hóa đơn không tồn tại");
        await guard.EnsurePropertyAccessAsync(invoice.PropertyId, ct);
        if (invoice.Status != InvoiceStatus.DRAFT)
            throw new BusinessException("Chỉ hóa đơn ở trạng thái nháp mới có thể cập nhật khoản mục");

        var items = await db.InvoiceItems.Where(i => i.InvoiceId == invoice.Id).ToListAsync(ct);
        var contractServices = await db.ContractServices.Where(s => s.ContractId == invoice.ContractId).ToListAsync(ct);
        var activeTenants = await db.ContractClients
            .CountAsync(c => c.ContractId == invoice.ContractId && c.IsActiveInContract, ct);

        foreach (var input in request.InvoiceItems)
        {
            var item = items.FirstOrDefault(i => i.Id == input.Id)
                ?? throw new BusinessException("Khoản mục không thuộc hóa đơn");
            if (IsCarryOverItem(item)) throw new BusinessException("Không thể sửa khoản mục nợ hóa đơn cũ");

            if (item.Type == InvoiceItemType.SERVICE_FEE)
            {
                var service = item.ContractServiceId is { } sid ? contractServices.FirstOrDefault(s => s.Id == sid) : null;
                if (service is null) throw new BusinessException("Dịch vụ không thuộc hợp đồng");
                ApplyServiceFee(item, service, input.HelperValue ?? item.HelperValue, activeTenants);
            }
            else
            {
                if (input.Amount is null or < 0) throw new BusinessException("Số tiền khoản mục không hợp lệ");
                item.Amount = Money.RoundMoney(input.Amount.Value);
            }
        }

        invoice.TotalAmount = Money.RoundMoney(items.Sum(i => i.Amount));
        invoice.RemainingAmount = invoice.TotalAmount - invoice.PaidAmount;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToDto(invoice, items);
    }

    public async Task<InvoiceCreatedDto> CancelAsync(CancelInvoiceRequest request, CancellationToken ct = default)
    {
        await using var tx = await db.BeginTransactionAsync(ct);
        var invoice = await db.LockByIdAsync<Invoice>(request.Id, ct) ?? throw new NotFoundException("Hóa đơn không tồn tại");
        await guard.EnsurePropertyAccessAsync(invoice.PropertyId, ct);
        var dto = await CancelCoreAsync(invoice, request.Reason ?? string.Empty, false, ct);
        await tx.CommitAsync(ct);
        return dto;
    }

    public async Task<InvoiceCreatedDto> CancelCoreAsync(Invoice lockedInvoice, string reason, bool fromContractFlow,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessException("Vui lòng nhập lý do hủy hóa đơn");
        if (lockedInvoice.Status != InvoiceStatus.DRAFT && lockedInvoice.Status != InvoiceStatus.PENDING)
            throw new BusinessException("Chỉ hóa đơn nháp hoặc chờ thanh toán mới có thể hủy");
        if (lockedInvoice.PaidAmount != 0)
            throw new BusinessException("Hóa đơn đã có thanh toán, không thể hủy");

        if (!fromContractFlow)
        {
            var contract = await db.Contracts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == lockedInvoice.ContractId, ct);
            if (contract?.Status == ContractStatus.WAITING_PAYMENT_INVOICE)
            {
                // Oldest non-cancelled invoice of the contract is the "first" one.
                var firstId = await db.Invoices
                    .Where(i => i.ContractId == lockedInvoice.ContractId && i.Status != InvoiceStatus.CANCELLED)
                    .OrderBy(i => i.CreatedAt).Select(i => i.Id).FirstOrDefaultAsync(ct);
                if (firstId == lockedInvoice.Id)
                    throw new BusinessException(
                        "Hóa đơn đầu tiên của hợp đồng đang chờ thanh toán chỉ có thể hủy trong luồng hợp đồng");
            }
        }

        var note = $"Lý do hủy: {reason.Trim()}";
        lockedInvoice.Status = InvoiceStatus.CANCELLED;
        lockedInvoice.Notes = string.IsNullOrWhiteSpace(lockedInvoice.Notes) ? note : $"{lockedInvoice.Notes}\n{note}";
        await db.SaveChangesAsync(ct);

        var items = await db.InvoiceItems.Where(i => i.InvoiceId == lockedInvoice.Id).ToListAsync(ct);
        return ToDto(lockedInvoice, items);
    }

    private static InvoiceCreatedDto ToDto(Invoice invoice, IEnumerable<InvoiceItem> items) =>
        new(invoice.Id, invoice.Code, invoice.ContractId, invoice.RoomId, invoice.PropertyId,
            invoice.Status, invoice.BillingPeriodStart, invoice.BillingPeriodEnd, invoice.DueDate,
            invoice.TotalAmount, invoice.PaidAmount, invoice.RemainingAmount, invoice.PreInvoiceId, invoice.Notes,
            items.Select(i => new InvoiceItemDto(i.Id, i.Name, i.Amount, i.Type, i.ContractServiceId,
                i.CalculationMethod, null, i.HelperValue, i.OldHelperValue)).ToList());

    /// <summary>This month's due day clamped to the month length, never before today.</summary>
    public static DateOnly ResolveDueDate(DateOnly today, int paymentDueDay)
    {
        var day = Math.Clamp(paymentDueDay, 1, DateTime.DaysInMonth(today.Year, today.Month));
        var due = new DateOnly(today.Year, today.Month, day);
        return due < today ? today : due;
    }
}
