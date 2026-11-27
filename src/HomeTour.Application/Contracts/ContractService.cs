using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Common.Paging;
using HomeTour.Application.Invoices;
using HomeTour.Domain.Constants;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Contracts;

public class ContractService(
    IAppDbContext db,
    IPropertyAccessGuard guard,
    ICurrentUser currentUser,
    IClock clock,
    ICodeGenerator codes,
    IContractChangeLogWriter changeLogs,
    IInvoicePaymentService payments,
    PreInvoiceContractMover mover,
    IInvoiceService invoices) : IContractService
{
    public async Task<ContractDetailDto> CancelPreInvoiceAsync(Guid id, CancelPreInvoiceRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new BusinessException("Vui lòng nhập lý do hủy hóa đơn");

        await using var tx = await db.BeginTransactionAsync(ct);

        // Lock order: contract, invoice, room.
        var contract = await db.LockByIdAsync<Contract>(id, ct) ?? throw new NotFoundException("Hợp đồng không tồn tại");
        await guard.EnsurePropertyAccessAsync(contract.PropertyId, ct);
        if (contract.Status != ContractStatus.WAITING_PAYMENT_INVOICE)
            throw new BusinessException("Hợp đồng không ở trạng thái chờ xác nhận thanh toán");

        var draftId = await db.Invoices
            .Where(i => i.ContractId == contract.Id && i.Status == InvoiceStatus.DRAFT)
            .OrderBy(i => i.CreatedAt)
            .Select(i => (Guid?)i.Id)
            .FirstOrDefaultAsync(ct)
            ?? throw new BusinessException("Không tìm thấy hóa đơn nháp để hủy");
        var invoice = await db.LockByIdAsync<Invoice>(draftId, ct) ?? throw new NotFoundException("Hóa đơn không tồn tại");

        var reason = request.Reason.Trim();
        await invoices.CancelCoreAsync(invoice, reason, true, ct);

        var metadata = System.Text.Json.JsonSerializer.Serialize(new { invoiceId = invoice.Id, invoiceCode = invoice.Code });
        await mover.MoveAsync(contract, ct, ChangeType.INVOICE_CANCEL, reason, metadata);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await LoadDetailAsync(contract.Id, ct);
    }

    public async Task<ContractDetailDto> ConfirmPaymentAsync(Guid id, ConfirmContractPaymentRequest request, CancellationToken ct = default)
    {
        await using var tx = await db.BeginTransactionAsync(ct);

        // Lock order: contract, invoice, room.
        var contract = await db.LockByIdAsync<Contract>(id, ct) ?? throw new NotFoundException("Hợp đồng không tồn tại");
        await guard.EnsurePropertyAccessAsync(contract.PropertyId, ct);
        if (contract.Status != ContractStatus.WAITING_PAYMENT_INVOICE)
            throw new BusinessException("Hợp đồng không ở trạng thái chờ xác nhận thanh toán");

        var payable = new[] { InvoiceStatus.DRAFT, InvoiceStatus.PENDING, InvoiceStatus.PARTIALLY_PAID, InvoiceStatus.OVERDUE };
        var target = await db.Invoices
            .Where(i => i.ContractId == contract.Id && payable.Contains(i.Status))
            .OrderBy(i => i.CreatedAt)
            .FirstOrDefaultAsync(ct)
            ?? throw new BusinessException("Không tìm thấy hóa đơn cần thanh toán");

        if (target.RemainingAmount > 0)
        {
            var outcome = await payments.ApplyPaymentAsync(new RecordPaymentRequest(
                target.Id, request.PaidAmount ?? target.RemainingAmount, request.IsCarryOver,
                request.PaymentMethod, request.Notes), ct);
            if (!outcome.IsPaid)
            {
                await tx.CommitAsync(ct);
                return await LoadDetailAsync(contract.Id, ct);
            }
            // ApplyPayment already moved the contract when it ended PAID.
            if (!outcome.ContractMoved) await mover.MoveAsync(contract, ct);
        }
        else
        {
            target.Status = InvoiceStatus.PAID;
            await mover.MoveAsync(contract, ct);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await LoadDetailAsync(contract.Id, ct);
    }

    public async Task<ContractDetailDto> CreateAsync(CreateContractRequest request, CancellationToken ct = default)
    {
        var ownerId = currentUser.UserId ?? throw new UnauthorizedException();
        await guard.EnsurePropertyAccessAsync(request.PropertyId, ct);
        var today = clock.Today;

        await using var tx = await db.BeginTransactionAsync(ct);

        // Step 1: room exists (inside the property) and is rentable.
        var room = await db.LockByIdAsync<Room>(request.RoomId, ct);
        if (room is null || room.PropertyId != request.PropertyId)
            throw new NotFoundException("Phòng không tồn tại");
        if (!StatusGroups.RENTABLE_ROOM_STATUSES.Contains(room.Status))
            throw new BusinessException("Phòng đang không sẵn sàng để cho thuê!");

        // Step 2: no overlap with slot-blocking contracts of the room.
        await EnsureNoOverlapAsync(room.Id, request.StartDate, request.EndDate, null, ct);

        // Step 3: tenants.
        var tenants = request.ContractClient;
        if (tenants.Count == 0) throw new BusinessException("Phải có ít nhất 1 người thuê");
        if (tenants.Count(t => t.IsLandlordClient) != 1)
            throw new BusinessException("Phải có ít nhất 1 người thuê chính");
        var phones = tenants.Select(t => PhoneNormalizer.Normalize(t.PhoneNumber)!).ToList();
        if (phones.Distinct().Count() != phones.Count)
            throw new BusinessException("Người này đã được thêm vào hợp đồng");

        var deposit = request.DepositAmountPaid ?? 0;
        var isPrepaid = request.IsPrepaidRoom ?? true;
        var contract = new Contract
        {
            Id = Guid.NewGuid(),
            PropertyId = request.PropertyId,
            RoomId = room.Id,
            PartnerClientCount = request.PartnerClientCount ?? tenants.Count,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            RentAmountAgreed = request.RentAmountAgreed,
            DepositAmountPaid = deposit,
            PaymentDueDay = request.PaymentDueDay,
            ContractScanURL = request.ContractScanURL,
            IsPrepaidRoom = isPrepaid,
            Notes = request.Notes,
            CarryDebtToNextInvoice = request.CarryDebtToNextInvoice,
            Status = ContractStatus.DRAFT,
        };

        // Step 4: reuse the owner's client by normalized phone, else create one.
        var existingClients = await db.Clients.Where(c => c.OwnerId == ownerId && phones.Contains(c.PhoneNumber)).ToListAsync(ct);
        for (var i = 0; i < tenants.Count; i++)
        {
            var t = tenants[i];
            var client = existingClients.FirstOrDefault(c => c.PhoneNumber == phones[i]);
            if (client is null)
            {
                client = new Client
                {
                    Id = Guid.NewGuid(),
                    OwnerId = ownerId,
                    FullName = t.FullName.Trim(),
                    PhoneNumber = phones[i],
                    Email = t.Email,
                    IdCardNumber = t.IdCardNumber,
                    IsActive = true,
                };
                db.Clients.Add(client);
            }
            db.ContractClients.Add(new ContractClient
            {
                Id = Guid.NewGuid(),
                ContractId = contract.Id,
                ClientId = client.Id,
                PropertyId = contract.PropertyId,
                Name = t.FullName.Trim(),
                IsLandlordClient = t.IsLandlordClient,
                MoveInDate = t.MoveInDate ?? request.StartDate,
                IsActiveInContract = true,
            });
        }

        // Step 5: contract services.
        foreach (var s in request.ContractServices)
            db.ContractServices.Add(new Domain.Entities.ContractService
            {
                Id = Guid.NewGuid(),
                ContractId = contract.Id,
                PropertyId = contract.PropertyId,
                Name = s.Name.Trim(),
                Price = s.Price,
                CalculationMethod = s.CalculationMethod,
                IsEnabled = s.IsEnabled,
                HelperValue = s.HelperValue,
                Notes = s.Notes,
            });

        // Step 6: code, insert as DRAFT, pre-invoice, outcome.
        contract.Code = await codes.NextAsync("CONTRACT", contract.PropertyId, ct);
        db.Contracts.Add(contract);
        await db.SaveChangesAsync(ct);

        var pre = PreInvoiceBuilder.Build(contract.StartDate, contract.RentAmountAgreed, deposit, isPrepaid, today);
        Guid? preInvoiceId = null;
        if (pre is not null)
        {
            var invoice = new Invoice
            {
                Id = Guid.NewGuid(),
                ContractId = contract.Id,
                RoomId = room.Id,
                PropertyId = contract.PropertyId,
                Code = await codes.NextAsync("INVOICE", contract.PropertyId, ct),
                BillingPeriodStart = pre.PeriodStart,
                BillingPeriodEnd = pre.PeriodEnd,
                DueDate = pre.DueDate,
                TotalAmount = pre.TotalAmount,
                PaidAmount = 0,
                RemainingAmount = pre.TotalAmount,
                Status = InvoiceStatus.DRAFT,
            };
            db.Invoices.Add(invoice);
            foreach (var item in pre.Items)
                db.InvoiceItems.Add(new InvoiceItem
                {
                    Id = Guid.NewGuid(),
                    InvoiceId = invoice.Id,
                    PropertyId = contract.PropertyId,
                    Name = item.Name,
                    Amount = item.Amount,
                    Type = item.Type,
                });
            preInvoiceId = invoice.Id;
        }

        var outcome = ContractRules.ResolveCreationOutcome(pre is not null, contract.StartDate, today);
        var oldStatus = ContractTransitions.Apply(contract, room, outcome);

        // Step 7: change log CREATE.
        changeLogs.Write(contract, ChangeType.CREATE, "Tạo hợp đồng", ChangeActor.USER,
            oldStatus: oldStatus, newStatus: contract.Status);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var detail = await LoadDetailAsync(contract.Id, ct);
        return detail with { PreInvoiceId = preInvoiceId };
    }

    public async Task<ContractDetailDto> ActivateAsync(Guid id, ActivateContractRequest request, CancellationToken ct = default)
    {
        await using var tx = await db.BeginTransactionAsync(ct);

        var contract = await db.LockByIdAsync<Contract>(id, ct) ?? throw new NotFoundException("Hợp đồng không tồn tại");
        await guard.EnsurePropertyAccessAsync(contract.PropertyId, ct);
        if (contract.Status != ContractStatus.PENDING_START)
            throw new BusinessException("Chỉ có thể kích hoạt hợp đồng đang chờ bắt đầu");

        var room = await db.LockByIdAsync<Room>(contract.RoomId, ct) ?? throw new NotFoundException("Phòng không tồn tại");
        var otherActive = await db.Contracts.AnyAsync(
            c => c.RoomId == room.Id && c.Id != contract.Id && c.Status == ContractStatus.ACTIVE, ct);
        if (otherActive)
            throw new BusinessException("Không thể kích hoạt hợp đồng vì đã có hợp đồng đang hoạt động cho phòng này");

        var oldStatus = ContractTransitions.Apply(contract, room, new ContractOutcome(ContractStatus.ACTIVE, RoomStatus.OCCUPIED));
        changeLogs.Write(contract, ChangeType.STATUS_CHANGE,
            string.IsNullOrWhiteSpace(request.Reason) ? "Kích hoạt hợp đồng" : request.Reason.Trim(),
            ChangeActor.USER, oldStatus: oldStatus, newStatus: contract.Status);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await LoadDetailAsync(contract.Id, ct);
    }

    public async Task<ContractDetailDto> DeactivateAsync(Guid id, DeactivateContractRequest request, CancellationToken ct = default)
    {
        var target = request.Status ?? ContractStatus.TERMINATED_EARLY;
        if (target is not (ContractStatus.TERMINATED_EARLY or ContractStatus.ENDED))
            throw new BusinessException("Trạng thái hợp đồng không hợp lệ");
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new BusinessException("Lý do hủy hợp đồng không được để trống");
        var today = clock.Today;

        await using var tx = await db.BeginTransactionAsync(ct);

        var contract = await db.LockByIdAsync<Contract>(id, ct) ?? throw new NotFoundException("Hợp đồng không tồn tại");
        await guard.EnsurePropertyAccessAsync(contract.PropertyId, ct);
        if (!StatusGroups.DEACTIVATABLE_CONTRACT_STATUSES.Contains(contract.Status))
            throw new NotFoundException("Hợp đồng không tồn tại");

        // Unpaid invoices block termination; DRAFT counts only while waiting for the pre-invoice payment.
        var blocking = StatusGroups.DEBT_INVOICE_STATUSES.ToList();
        if (contract.Status == ContractStatus.WAITING_PAYMENT_INVOICE) blocking.Add(InvoiceStatus.DRAFT);
        var unpaid = await db.Invoices.AsNoTracking()
            .Where(i => i.ContractId == contract.Id && blocking.Contains(i.Status))
            .OrderBy(i => i.DueDate)
            .Select(i => new { i.Id, i.Code, i.Status, i.DueDate, i.TotalAmount })
            .ToListAsync(ct);
        if (unpaid.Count > 0)
            throw new ConflictException(
                "Hợp đồng còn hóa đơn chưa thanh toán, vui lòng xử lý trước khi kết thúc",
                new
                {
                    code = "CONTRACT_HAS_UNPAID_INVOICES",
                    contractId = contract.Id,
                    invoices = unpaid.Select(i => new { id = i.Id, code = i.Code, status = i.Status, dueDate = i.DueDate, totalAmount = i.TotalAmount }).ToList(),
                });

        // Release the room via the shared rule.
        var room = await db.LockByIdAsync<Room>(contract.RoomId, ct) ?? throw new NotFoundException("Phòng không tồn tại");
        var hasOtherActive = await db.Contracts.AnyAsync(
            c => c.RoomId == room.Id && c.Id != contract.Id && c.Status == ContractStatus.ACTIVE, ct);
        var roomStatus = ContractRules.ResolveRoomAfterRelease(contract.StartDate, today, hasOtherActive, room.Status);

        var oldStatus = ContractTransitions.Apply(contract, room, new ContractOutcome(target, roomStatus));
        if (request.TerminationDate is { } termination) contract.EndDate = termination;

        changeLogs.Write(contract, ChangeType.TERMINATE, request.Reason.Trim(), ChangeActor.USER,
            oldStatus: oldStatus, newStatus: contract.Status);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await LoadDetailAsync(contract.Id, ct);
    }

    /// <summary>Spec 6.1 step 2: throws when the range overlaps a slot-blocking contract of the room (optionally excluding one).</summary>
    private async Task EnsureNoOverlapAsync(Guid roomId, DateOnly start, DateOnly? end, Guid? excludeContractId, CancellationToken ct)
    {
        var blocking = StatusGroups.SLOT_BLOCKING_CONTRACT_STATUSES.ToList();
        var existing = await db.Contracts.AsNoTracking()
            .Where(c => c.RoomId == roomId && blocking.Contains(c.Status) && c.Id != excludeContractId)
            .Select(c => new { c.StartDate, c.EndDate })
            .ToListAsync(ct);
        if (existing.Any(c => DateRangeRules.Overlaps(start, end, c.StartDate, c.EndDate)))
            throw new BusinessException("Phòng đã có hợp đồng trong khoảng thời gian này");
    }

    public async Task<ContractDetailDto> RenewAsync(Guid id, RenewContractRequest request, CancellationToken ct = default)
    {
        var today = clock.Today;
        await using var tx = await db.BeginTransactionAsync(ct);

        var old = await db.LockByIdAsync<Contract>(id, ct) ?? throw new NotFoundException("Hợp đồng không tồn tại");
        await guard.EnsurePropertyAccessAsync(old.PropertyId, ct);
        if (old.Status is not (ContractStatus.ACTIVE or ContractStatus.EXPIRED))
            throw new BusinessException("Chỉ có thể gia hạn hợp đồng đang hoạt động hoặc đã hết hạn");
        if (old.EndDate is not { } oldEnd)
            throw new BusinessException("Hợp đồng không có ngày kết thúc nên không thể gia hạn");

        var start = oldEnd.AddDays(1);
        if (request.NewEndDate is { } ne && ne < start)
            throw new BusinessException("Ngày kết thúc mới phải sau ngày kết thúc của hợp đồng hiện tại");
        if (request.RentAmountAgreed is < 0)
            throw new BusinessException("Giá thuê không hợp lệ");

        var room = await db.LockByIdAsync<Room>(old.RoomId, ct) ?? throw new NotFoundException("Phòng không tồn tại");
        await EnsureNoOverlapAsync(room.Id, start, request.NewEndDate, old.Id, ct);

        var contract = new Contract
        {
            Id = Guid.NewGuid(),
            PropertyId = old.PropertyId,
            RoomId = room.Id,
            PartnerClientCount = old.PartnerClientCount,
            StartDate = start,
            EndDate = request.NewEndDate,
            RentAmountAgreed = request.RentAmountAgreed ?? old.RentAmountAgreed,
            DepositAmountPaid = 0, // the deposit carries over from the old contract
            PaymentDueDay = old.PaymentDueDay,
            ContractScanURL = null,
            IsPrepaidRoom = old.IsPrepaidRoom,
            Notes = old.Notes,
            CarryDebtToNextInvoice = old.CarryDebtToNextInvoice,
            Status = ContractStatus.DRAFT,
        };

        var tenants = await db.ContractClients.AsNoTracking()
            .Where(x => x.ContractId == old.Id && x.IsActiveInContract).ToListAsync(ct);
        foreach (var t in tenants)
            db.ContractClients.Add(new ContractClient
            {
                Id = Guid.NewGuid(),
                ContractId = contract.Id,
                ClientId = t.ClientId,
                PropertyId = contract.PropertyId,
                Name = t.Name,
                IsLandlordClient = t.IsLandlordClient,
                MoveInDate = start,
                IsActiveInContract = true,
            });

        var services = await db.ContractServices.AsNoTracking().Where(x => x.ContractId == old.Id).ToListAsync(ct);
        foreach (var s in services)
            db.ContractServices.Add(new Domain.Entities.ContractService
            {
                Id = Guid.NewGuid(),
                ContractId = contract.Id,
                PropertyId = contract.PropertyId,
                Name = s.Name,
                Price = s.Price,
                CalculationMethod = s.CalculationMethod,
                IsEnabled = s.IsEnabled,
                HelperValue = s.HelperValue,
                Notes = s.Notes,
            });

        contract.Code = await codes.NextAsync("CONTRACT", contract.PropertyId, ct);
        db.Contracts.Add(contract);
        await db.SaveChangesAsync(ct);

        // No deposit and no pre-invoice: the new contract is ACTIVE once started, otherwise PENDING_START.
        var outcome = ContractRules.ResolveCreationOutcome(false, start, today);
        var draftStatus = ContractTransitions.Apply(contract, room, outcome);
        changeLogs.Write(contract, ChangeType.EXTEND, $"Gia hạn từ hợp đồng {old.Code}", ChangeActor.USER,
            oldStatus: draftStatus, newStatus: contract.Status);

        // Old contract ends unless it still has unpaid invoices.
        var debt = StatusGroups.DEBT_INVOICE_STATUSES.ToList();
        var hasUnpaid = await db.Invoices.AnyAsync(i => i.ContractId == old.Id && debt.Contains(i.Status), ct);
        var previous = old.Status;
        if (!hasUnpaid) old.Status = ContractStatus.ENDED;
        changeLogs.Write(old, ChangeType.EXTEND, $"Gia hạn sang hợp đồng {contract.Code}", ChangeActor.USER,
            oldStatus: previous, newStatus: old.Status);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await LoadDetailAsync(contract.Id, ct);
    }

    private static readonly FilterMap<Contract> Filters = new()
    {
        ["propertyId"] = (q, v) => FilterParse.Guid(v, out var id) ? q.Where(x => x.PropertyId == id) : q,
        ["roomId"] = (q, v) => FilterParse.Guid(v, out var id) ? q.Where(x => x.RoomId == id) : q,
        ["status"] = (q, v) => FilterParse.Enum<ContractStatus>(v, out var s) ? q.Where(x => x.Status == s) : q,
    };

    private static readonly SortMap<Contract> Sorts = new()
    {
        ["code"] = x => x.Code,
        ["startDate"] = x => x.StartDate,
        ["status"] = x => x.Status,
        ["createdAt"] = x => x.CreatedAt,
    };

    private static ContractListItemDto ToListItem(Contract c) => new(
        c.Id, c.PropertyId, c.Code, c.RoomId, c.Room.Name, c.Status, c.StartDate, c.EndDate,
        c.RentAmountAgreed, c.DepositAmountPaid,
        c.Clients.Where(x => x.IsLandlordClient).Select(x => x.Name).FirstOrDefault(), c.CreatedAt);

    public async Task<PagedResult<ContractListItemDto>> ListAsync(PagedQuery query, CancellationToken ct = default)
    {
        // An explicit foreign propertyId filter is a 403, not an empty page.
        if (query.Filters.TryGetValue("propertyId", out var pid) && Guid.TryParse(pid, out var propertyId))
            await guard.EnsurePropertyAccessAsync(propertyId, ct);

        var page = await db.Contracts.AsNoTracking().Include(c => c.Room).Include(c => c.Clients).ToPagedResultAsync(
            query, Filters, Sorts,
            q => q.OrderByDescending(x => x.CreatedAt),
            (q, key) =>
            {
                var k = key.ToLower();
                return q.Where(x => x.Code.ToLower().Contains(k) || x.Room.Name.ToLower().Contains(k)
                    || x.Clients.Any(t => t.Name.ToLower().Contains(k)));
            }, ct);

        var items = page.Items.Select(ToListItem).ToList();
        return new PagedResult<ContractListItemDto>(items, page.Total, page.Limit, page.Offset);
    }

    public Task<ContractDetailDto> GetAsync(Guid id, CancellationToken ct = default) => LoadDetailAsync(id, ct);

    public async Task<IReadOnlyList<ContractListItemDto>> GetByRoomAsync(Guid roomId, CancellationToken ct = default)
    {
        if (!await db.Rooms.AnyAsync(r => r.Id == roomId, ct)) throw new NotFoundException("Phòng không tồn tại");
        var list = await db.Contracts.AsNoTracking().Include(c => c.Room).Include(c => c.Clients)
            .Where(c => c.RoomId == roomId).OrderByDescending(c => c.CreatedAt).ToListAsync(ct);
        return list.Select(ToListItem).ToList();
    }

    public async Task<IReadOnlyList<ContractChangeLogDto>> GetHistoryAsync(Guid id, CancellationToken ct = default)
    {
        if (!await db.Contracts.AnyAsync(c => c.Id == id, ct)) throw new NotFoundException("Hợp đồng không tồn tại");
        var logs = await db.ContractChangeLogs.AsNoTracking().Include(l => l.Details)
            .Where(l => l.ContractId == id).OrderByDescending(l => l.CreatedAt).ToListAsync(ct);
        return logs.Select(l => new ContractChangeLogDto(l.Id, l.ChangeType, l.ChangeReason, l.Metadata, l.Actor,
            l.CreatedAt,
            l.Details.OrderBy(d => d.Field).Select(d => new ContractChangeDetailDto(d.Id, d.Field, d.OldValue, d.NewValue))
                .ToList())).ToList();
    }

    public async Task<ContractDetailDto> UpdateAsync(UpdateContractRequest request, CancellationToken ct = default)
    {
        await using var tx = await db.BeginTransactionAsync(ct);

        var contract = await db.LockByIdAsync<Contract>(request.Id, ct) ?? throw new NotFoundException("Hợp đồng không tồn tại");
        await guard.EnsurePropertyAccessAsync(contract.PropertyId, ct);
        if (contract.Status is ContractStatus.ENDED or ContractStatus.TERMINATED_EARLY)
            throw new BusinessException("Không thể sửa hợp đồng đã kết thúc");

        var changes = new List<(string Field, object? Old, object? New)>();

        var newNotes = request.Notes is null ? contract.Notes : NullIfEmpty(request.Notes);
        if (newNotes != contract.Notes) { changes.Add(("notes", contract.Notes, newNotes)); contract.Notes = newNotes; }
        var newScan = request.ContractScanURL is null ? contract.ContractScanURL : NullIfEmpty(request.ContractScanURL);
        if (newScan != contract.ContractScanURL)
        {
            changes.Add(("contractScanURL", contract.ContractScanURL, newScan));
            contract.ContractScanURL = newScan;
        }

        var rent = request.RentAmountAgreed ?? contract.RentAmountAgreed;
        var deposit = request.DepositAmountPaid ?? contract.DepositAmountPaid;
        var dueDay = request.PaymentDueDay ?? contract.PaymentDueDay;
        var start = request.StartDate ?? contract.StartDate;
        var end = request.EndDate ?? contract.EndDate;
        var financialChanged = rent != contract.RentAmountAgreed || deposit != contract.DepositAmountPaid
            || dueDay != contract.PaymentDueDay || start != contract.StartDate || end != contract.EndDate;

        if (financialChanged)
        {
            var editableStatus = contract.Status is ContractStatus.DRAFT or ContractStatus.WAITING_PAYMENT_INVOICE;
            var hasPayment = await db.Invoices.AnyAsync(i => i.ContractId == contract.Id && i.PaidAmount > 0, ct);
            if (!editableStatus || hasPayment)
                throw new BusinessException("Không thể sửa điều khoản tài chính của hợp đồng đã có thanh toán");
            if (end is { } e && e < start)
                throw new BusinessException("Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu");
            if (start != contract.StartDate || end != contract.EndDate)
                await EnsureNoOverlapAsync(contract.RoomId, start, end, contract.Id, ct);

            if (rent != contract.RentAmountAgreed) changes.Add(("rentAmountAgreed", contract.RentAmountAgreed, rent));
            if (deposit != contract.DepositAmountPaid) changes.Add(("depositAmountPaid", contract.DepositAmountPaid, deposit));
            if (dueDay != contract.PaymentDueDay) changes.Add(("paymentDueDay", contract.PaymentDueDay, dueDay));
            if (start != contract.StartDate) changes.Add(("startDate", contract.StartDate, start));
            if (end != contract.EndDate) changes.Add(("endDate", contract.EndDate, end));
            contract.RentAmountAgreed = rent;
            contract.DepositAmountPaid = deposit;
            contract.PaymentDueDay = dueDay;
            contract.StartDate = start;
            contract.EndDate = end;
        }

        if (changes.Count > 0)
        {
            var log = changeLogs.Write(contract, ChangeType.UPDATE, "Cập nhật hợp đồng", ChangeActor.USER);
            foreach (var (field, oldValue, newValue) in changes)
                db.ContractChangeDetails.Add(new ContractChangeDetail
                {
                    Id = Guid.NewGuid(),
                    ChangeLogId = log.Id,
                    ContractId = contract.Id,
                    PropertyId = contract.PropertyId,
                    Field = field,
                    OldValue = System.Text.Json.JsonSerializer.Serialize(oldValue),
                    NewValue = System.Text.Json.JsonSerializer.Serialize(newValue),
                });
            await db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
        return await LoadDetailAsync(contract.Id, ct);
    }

    private static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private async Task<ContractDetailDto> LoadDetailAsync(Guid id, CancellationToken ct)
    {
        var c = await db.Contracts.AsNoTracking()
                    .Include(x => x.Room)
                    .Include(x => x.Clients).ThenInclude(cc => cc.Client)
                    .Include(x => x.Services)
                    .Include(x => x.Invoices)
                    .FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException();

        return new ContractDetailDto(
            c.Id, c.PropertyId, c.Code, c.RoomId, c.Room.Name, c.PartnerClientCount, c.StartDate, c.EndDate,
            c.RentAmountAgreed, c.DepositAmountPaid, c.PaymentDueDay, c.ContractScanURL, c.IsPrepaidRoom, c.Status,
            c.Notes, c.CarryDebtToNextInvoice,
            c.Clients.OrderByDescending(x => x.IsLandlordClient).ThenBy(x => x.Name)
                .Select(x => new ContractClientDto(x.Id, x.ClientId, x.Name, x.Client.PhoneNumber, x.IsLandlordClient,
                    x.MoveInDate, x.MoveOutDate, x.IsActiveInContract)).ToList(),
            c.Services.OrderBy(x => x.Name)
                .Select(x => new ContractServiceDto(x.Id, x.Name, x.Price, x.CalculationMethod, x.IsEnabled,
                    x.HelperValue, x.Notes)).ToList(),
            c.Invoices.OrderBy(x => x.BillingPeriodStart)
                .Select(x => new ContractInvoiceDto(x.Id, x.Code, x.Status, x.BillingPeriodStart, x.BillingPeriodEnd,
                    x.DueDate, x.TotalAmount, x.PaidAmount, x.RemainingAmount)).ToList(),
            null);
    }
}
