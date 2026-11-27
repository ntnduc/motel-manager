using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Common.Paging;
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

    // Vietnam has no DST: a calendar day starts at 17:00 UTC of the previous day.
    private static readonly TimeSpan VnOffset = TimeSpan.FromHours(7);

    private static DateTime DayStartUtc(DateOnly day) =>
        DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue) - VnOffset, DateTimeKind.Utc);

    private static FilterMap<Invoice> BuildFilters(DateOnly today) => new()
    {
        ["contractId"] = (q, v) => FilterParse.Guid(v, out var id) ? q.Where(x => x.ContractId == id) : q,
        ["roomId"] = (q, v) => FilterParse.Guid(v, out var id) ? q.Where(x => x.RoomId == id) : q,
        ["propertyId"] = (q, v) => FilterParse.Guid(v, out var id) ? q.Where(x => x.PropertyId == id) : q,
        ["status"] = (q, v) => FilterParse.Enum<InvoiceStatus>(v, out var s) ? q.Where(x => x.Status == s) : q,
        // Repeated statuses arrive comma-joined; invalid entries are skipped.
        ["statuses"] = (q, v) =>
        {
            var list = new List<InvoiceStatus>();
            foreach (var part in v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (FilterParse.Enum<InvoiceStatus>(part, out var s)) list.Add(s);
            return list.Count > 0 ? q.Where(x => list.Contains(x.Status)) : q;
        },
        ["createdFrom"] = (q, v) => DateOnly.TryParse(v, System.Globalization.CultureInfo.InvariantCulture, out var d)
            ? CreatedAtOrAfter(q, DayStartUtc(d)) : q,
        // Inclusive by day: strictly before the start of the next day.
        ["createdTo"] = (q, v) => DateOnly.TryParse(v, System.Globalization.CultureInfo.InvariantCulture, out var d)
            ? CreatedBefore(q, DayStartUtc(d.AddDays(1))) : q,
        ["overdue"] = (q, v) => bool.TryParse(v, out var on) && on
            ? q.Where(x => x.Status != InvoiceStatus.PAID && x.Status != InvoiceStatus.CANCELLED
                && x.Status != InvoiceStatus.DRAFT && x.DueDate < today)
            : q,
    };

    private static IQueryable<Invoice> CreatedAtOrAfter(IQueryable<Invoice> q, DateTime boundary) =>
        q.Where(x => x.CreatedAt >= boundary);

    private static IQueryable<Invoice> CreatedBefore(IQueryable<Invoice> q, DateTime boundary) =>
        q.Where(x => x.CreatedAt < boundary);

    private static readonly SortMap<Invoice> Sorts = new()
    {
        ["code"] = x => x.Code,
        ["createdAt"] = x => x.CreatedAt,
        ["dueDate"] = x => x.DueDate,
        ["status"] = x => x.Status,
        ["totalAmount"] = x => x.TotalAmount,
        ["billingPeriodStart"] = x => x.BillingPeriodStart,
    };

    public async Task<PagedResult<InvoiceListItemDto>> ListAsync(PagedQuery query, CancellationToken ct = default)
    {
        // An explicit foreign propertyId filter is a 403, not an empty page.
        if (query.Filters.TryGetValue("propertyId", out var pid) && Guid.TryParse(pid, out var propertyId))
            await guard.EnsurePropertyAccessAsync(propertyId, ct);

        var page = await db.Invoices.AsNoTracking().Include(i => i.Room).Include(i => i.Contract).ToPagedResultAsync(
            query, BuildFilters(clock.Today), Sorts,
            q => q.OrderByDescending(x => x.CreatedAt),
            (q, key) =>
            {
                var k = key.ToLower();
                return q.Where(x => x.Code.ToLower().Contains(k) || x.Room.Name.ToLower().Contains(k)
                    || x.Contract.Code.ToLower().Contains(k)
                    || x.Contract.Clients.Any(t => t.Name.ToLower().Contains(k)));
            }, ct);

        var items = page.Items.Select(i => new InvoiceListItemDto(
            i.Id, i.Code, i.ContractId, i.Contract.Code, i.RoomId, i.Room.Name, i.PropertyId, i.Status,
            i.BillingPeriodStart, i.BillingPeriodEnd, i.DueDate, i.TotalAmount, i.PaidAmount, i.RemainingAmount,
            i.CreatedAt)).ToList();
        return new PagedResult<InvoiceListItemDto>(items, page.Total, page.Limit, page.Offset);
    }

    public async Task<InvoiceDetailDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var i = await db.Invoices.AsNoTracking()
                    .Include(x => x.Contract).Include(x => x.Room).Include(x => x.Property)
                    .Include(x => x.Items).Include(x => x.Payments)
                    .FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Hóa đơn không tồn tại");
        await guard.EnsurePropertyAccessAsync(i.PropertyId, ct);

        var tenants = await db.ContractClients.AsNoTracking().Include(c => c.Client)
            .Where(c => c.ContractId == i.ContractId)
            .OrderByDescending(c => c.IsLandlordClient).ThenBy(c => c.Name).ToListAsync(ct);

        return new InvoiceDetailDto(
            i.Id, i.Code, i.Status, i.BillingPeriodStart, i.BillingPeriodEnd, i.DueDate, i.TotalAmount,
            i.PaidAmount, i.RemainingAmount, i.CarriedOverAmount, i.PreInvoiceId, i.Notes, i.CreatedAt,
            new InvoiceContractDto(i.Contract.Id, i.Contract.Code, i.Contract.Status, i.Contract.StartDate, i.Contract.EndDate),
            tenants.Select(t => new InvoiceTenantDto(t.Id, t.ClientId, t.Name, t.Client.PhoneNumber,
                t.IsLandlordClient, t.IsActiveInContract)).ToList(),
            new InvoiceRoomDto(i.Room.Id, i.Room.Name),
            new InvoicePropertyDto(i.Property.Id, i.Property.Name, i.Property.Address),
            i.Items.OrderBy(x => x.CreatedAt).ThenBy(x => x.Name)
                .Select(x => new InvoiceItemDto(x.Id, x.Name, x.Amount, x.Type, x.ContractServiceId,
                    x.CalculationMethod, null, x.HelperValue, x.OldHelperValue)).ToList(),
            i.Payments.OrderBy(x => x.PaymentDate).ThenBy(x => x.CreatedAt)
                .Select(x => new InvoicePaymentDto(x.Id, x.PaymentDate, x.Amount, x.Type, x.PaymentMethod, x.Notes,
                    x.CreatedAt)).ToList());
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
