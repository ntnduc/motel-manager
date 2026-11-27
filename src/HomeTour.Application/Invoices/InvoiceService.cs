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

        return new InvoiceCreatedDto(invoice.Id, invoice.Code, invoice.ContractId, invoice.RoomId, invoice.PropertyId,
            invoice.Status, invoice.BillingPeriodStart, invoice.BillingPeriodEnd, invoice.DueDate,
            invoice.TotalAmount, invoice.PaidAmount, invoice.RemainingAmount, invoice.PreInvoiceId, invoice.Notes,
            items.Select(i => new InvoiceItemDto(i.Id, i.Name, i.Amount, i.Type, i.ContractServiceId,
                i.CalculationMethod, null, i.HelperValue, i.OldHelperValue)).ToList());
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

        // Price, method and old reading come from the server, never from the client.
        var helper = input.HelperValue;
        if (service.CalculationMethod == ServiceCalculationMethod.FIXED_PER_PERSON && helper is null)
            helper = activeTenants;
        var isMeter = service.CalculationMethod == ServiceCalculationMethod.PER_UNIT_SIMPLE;
        decimal? oldReading = isMeter ? service.HelperValue ?? 0m : null;

        var result = ServiceAmountCalculator.Calculate(service.CalculationMethod, service.Price, helper, oldReading);
        if (!result.IsValid) throw new BusinessException(result.Error!);

        item.Name = string.IsNullOrWhiteSpace(item.Name) ? service.Name : item.Name;
        item.Amount = result.Amount;
        item.ContractServiceId = service.Id;
        item.CalculationMethod = service.CalculationMethod;
        item.HelperValue = helper;
        item.OldHelperValue = oldReading;
        return item;
    }

    /// <summary>This month's due day clamped to the month length, never before today.</summary>
    public static DateOnly ResolveDueDate(DateOnly today, int paymentDueDay)
    {
        var day = Math.Clamp(paymentDueDay, 1, DateTime.DaysInMonth(today.Year, today.Month));
        var due = new DateOnly(today.Year, today.Month, day);
        return due < today ? today : due;
    }
}
