using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Contracts;
using HomeTour.Application.Invoices;
using HomeTour.Application.Jobs;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ContractService = HomeTour.Domain.Entities.ContractService;

namespace HomeTour.Domain.Tests;

public class InvoicePaymentTests
{
    private class FakeUser(Guid? id) : ICurrentUser
    {
        public Guid? UserId { get; } = id;
        public bool IsAuthenticated => UserId.HasValue;
    }

    private class FixedClock(DateOnly today) : IClock
    {
        public DateTime Now => today.ToDateTime(TimeOnly.MinValue);
        public DateOnly Today => today;
    }

    private readonly Guid _me = Guid.NewGuid();
    private readonly AppDbContext _db;
    private readonly InvoicePaymentService _sut;

    public InvoicePaymentTests()
    {
        var user = new FakeUser(_me);
        _db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, user);
        var clock = new FixedClock(new DateOnly(2026, 3, 10));
        var logs = new ContractChangeLogWriter(_db);
        _sut = new InvoicePaymentService(_db, new PropertyAccessGuard(_db, user), clock, new MeterReadingWriter(_db),
            new PreInvoiceContractMover(_db, clock, logs),
            new StatusSyncService(_db, clock, logs, NullLogger<StatusSyncService>.Instance));
    }

    private record Seeded(Invoice Invoice, Contract Contract, Room Room, ContractService Meter);

    private async Task<Seeded> Seed(InvoiceStatus status = InvoiceStatus.PENDING, decimal total = 1_000_000m,
        decimal paid = 0m, ContractStatus contractStatus = ContractStatus.ACTIVE,
        DateOnly? start = null, DateOnly? due = null, Guid? preInvoiceId = null)
    {
        var p = new Property { OwnerId = _me, Name = "P", Address = "x", PaymentDate = 5 };
        _db.Properties.Add(p);
        await _db.SaveChangesAsync();
        var r = new Room { PropertyId = p.Id, Name = "R1", RentAmount = 1_000_000, DefaultPaymentDueDay = 5,
            Status = RoomStatus.PENDING_DEPOSIT };
        _db.Rooms.Add(r);
        await _db.SaveChangesAsync();
        var c = new Contract
        {
            PropertyId = p.Id, RoomId = r.Id, Code = "C1", Status = contractStatus,
            StartDate = start ?? new DateOnly(2026, 1, 1), RentAmountAgreed = 1_000_000, PaymentDueDay = 5,
        };
        _db.Contracts.Add(c);
        var meter = new ContractService { ContractId = c.Id, PropertyId = p.Id, Name = "Điện", Price = 3500,
            CalculationMethod = ServiceCalculationMethod.PER_UNIT_SIMPLE, HelperValue = 100 };
        _db.ContractServices.Add(meter);
        var inv = new Invoice
        {
            ContractId = c.Id, RoomId = r.Id, PropertyId = p.Id, Code = "INV-1", Status = status,
            BillingPeriodStart = new DateOnly(2026, 3, 1), BillingPeriodEnd = new DateOnly(2026, 3, 31),
            DueDate = due ?? new DateOnly(2026, 3, 31), TotalAmount = total, PaidAmount = paid,
            RemainingAmount = total - paid, PreInvoiceId = preInvoiceId,
        };
        _db.Invoices.Add(inv);
        _db.InvoiceItems.Add(new InvoiceItem { InvoiceId = inv.Id, PropertyId = p.Id, Name = "Điện", Amount = 35_000m,
            Type = InvoiceItemType.SERVICE_FEE, ContractServiceId = meter.Id,
            CalculationMethod = ServiceCalculationMethod.PER_UNIT_SIMPLE, HelperValue = 110, OldHelperValue = 100 });
        await _db.SaveChangesAsync();
        return new Seeded(inv, c, r, meter);
    }

    [Fact]
    public async Task Partial_payment_creates_payment_row()
    {
        var s = await Seed();
        var dto = await _sut.RecordPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 400_000m, Notes: "n"));

        dto.Status.Should().Be(InvoiceStatus.PARTIALLY_PAID);
        dto.PaidAmount.Should().Be(400_000m);
        dto.RemainingAmount.Should().Be(600_000m);
        var pay = await _db.Payments.SingleAsync();
        pay.Amount.Should().Be(400_000m);
        pay.Type.Should().Be(PaymentType.IN);
        pay.PaymentMethod.Should().Be("CASH");
        pay.PaymentDate.Should().Be(new DateOnly(2026, 3, 10));
    }

    [Fact]
    public async Task Full_payment_marks_paid()
    {
        var s = await Seed();
        var dto = await _sut.RecordPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 1_000_000m, PaymentMethod: "BANK"));
        dto.Status.Should().Be(InvoiceStatus.PAID);
        dto.RemainingAmount.Should().Be(0m);
        (await _db.Payments.SingleAsync()).PaymentMethod.Should().Be("BANK");
    }

    [Fact]
    public async Task Carry_over_partial_marks_paid_and_records_debt()
    {
        var s = await Seed();
        var dto = await _sut.RecordPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 300_000m, IsCarryOver: true));
        dto.Status.Should().Be(InvoiceStatus.PAID);
        dto.RemainingAmount.Should().Be(0m);
        (await _db.Invoices.FindAsync(s.Invoice.Id))!.CarriedOverAmount.Should().Be(700_000m);
    }

    [Fact]
    public async Task Carry_over_with_zero_amount_creates_no_payment_row()
    {
        var s = await Seed();
        var dto = await _sut.RecordPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 0m, IsCarryOver: true));
        dto.Status.Should().Be(InvoiceStatus.PAID);
        (await _db.Invoices.FindAsync(s.Invoice.Id))!.CarriedOverAmount.Should().Be(1_000_000m);
        (await _db.Payments.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Draft_is_published_and_meter_written_back()
    {
        var s = await Seed(InvoiceStatus.DRAFT);
        var dto = await _sut.RecordPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 100_000m));
        dto.Status.Should().Be(InvoiceStatus.PARTIALLY_PAID);
        (await _db.ContractServices.FindAsync(s.Meter.Id))!.HelperValue.Should().Be(110m);
    }

    [Fact]
    public async Task Overdue_invoice_with_no_payment_resolves_status_from_rules()
    {
        var s = await Seed(InvoiceStatus.OVERDUE, due: new DateOnly(2026, 3, 1));
        var dto = await _sut.RecordPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 1m));
        dto.Status.Should().Be(InvoiceStatus.PARTIALLY_PAID);
    }

    [Fact]
    public async Task Previous_invoice_in_debt_status_is_settled()
    {
        var prev = await Seed(InvoiceStatus.PARTIALLY_PAID, paid: 200_000m);
        var s = await Seed(preInvoiceId: prev.Invoice.Id);
        await _sut.RecordPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 100_000m));

        var reloaded = (await _db.Invoices.FindAsync(prev.Invoice.Id))!;
        reloaded.Status.Should().Be(InvoiceStatus.PAID);
        reloaded.RemainingAmount.Should().Be(0m);
    }

    [Fact]
    public async Task Previous_invoice_not_in_debt_status_is_untouched()
    {
        var prev = await Seed(InvoiceStatus.CANCELLED);
        var s = await Seed(preInvoiceId: prev.Invoice.Id);
        await _sut.RecordPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 100_000m));
        (await _db.Invoices.FindAsync(prev.Invoice.Id))!.Status.Should().Be(InvoiceStatus.CANCELLED);
    }

    [Fact]
    public async Task Paid_first_invoice_activates_started_contract_and_logs()
    {
        var s = await Seed(contractStatus: ContractStatus.WAITING_PAYMENT_INVOICE);
        var outcome = await _sut.ApplyPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 1_000_000m));

        outcome.IsPaid.Should().BeTrue();
        outcome.ContractMoved.Should().BeTrue();
        (await _db.Contracts.FindAsync(s.Contract.Id))!.Status.Should().Be(ContractStatus.ACTIVE);
        (await _db.Rooms.FindAsync(s.Room.Id))!.Status.Should().Be(RoomStatus.OCCUPIED);
        var log = await _db.ContractChangeLogs.SingleAsync();
        log.ChangeType.Should().Be(ChangeType.STATUS_CHANGE);
        log.ChangeReason.Should().Be("Xác nhận thanh toán hóa đơn đầu tiên");
    }

    [Fact]
    public async Task Paid_first_invoice_of_future_contract_goes_pending_start_and_leaves_room()
    {
        var s = await Seed(contractStatus: ContractStatus.WAITING_PAYMENT_INVOICE, start: new DateOnly(2026, 6, 1));
        await _sut.ApplyPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 1_000_000m));
        (await _db.Contracts.FindAsync(s.Contract.Id))!.Status.Should().Be(ContractStatus.PENDING_START);
        (await _db.Rooms.FindAsync(s.Room.Id))!.Status.Should().Be(RoomStatus.PENDING_DEPOSIT);
    }

    [Fact]
    public async Task Partial_payment_keeps_contract_waiting()
    {
        var s = await Seed(contractStatus: ContractStatus.WAITING_PAYMENT_INVOICE);
        var outcome = await _sut.ApplyPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 10m));
        outcome.IsPaid.Should().BeFalse();
        outcome.ContractMoved.Should().BeFalse();
        (await _db.Contracts.FindAsync(s.Contract.Id))!.Status.Should().Be(ContractStatus.WAITING_PAYMENT_INVOICE);
    }

    [Fact]
    public async Task Contract_move_fails_when_another_contract_is_active_on_room()
    {
        var s = await Seed(contractStatus: ContractStatus.WAITING_PAYMENT_INVOICE);
        _db.Contracts.Add(new Contract { PropertyId = s.Room.PropertyId, RoomId = s.Room.Id, Code = "C2",
            Status = ContractStatus.ACTIVE, StartDate = new DateOnly(2026, 1, 1) });
        await _db.SaveChangesAsync();

        var act = () => _sut.ApplyPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 1_000_000m));
        (await act.Should().ThrowAsync<BusinessException>())
            .WithMessage("Không thể kích hoạt hợp đồng vì đã có hợp đồng đang hoạt động cho phòng này");
    }

    [Fact]
    public async Task Status_and_amount_messages()
    {
        var paid = await Seed(InvoiceStatus.PAID);
        var a1 = () => _sut.RecordPaymentAsync(new RecordPaymentRequest(paid.Invoice.Id, 1m));
        (await a1.Should().ThrowAsync<BusinessException>()).WithMessage("Hóa đơn đã được thanh toán");

        var cancelled = await Seed(InvoiceStatus.CANCELLED);
        var a2 = () => _sut.RecordPaymentAsync(new RecordPaymentRequest(cancelled.Invoice.Id, 1m));
        (await a2.Should().ThrowAsync<BusinessException>()).WithMessage("Hóa đơn đã bị hủy");

        var s = await Seed();
        var a3 = () => _sut.RecordPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 0m));
        (await a3.Should().ThrowAsync<BusinessException>()).WithMessage("Số tiền thanh toán phải lớn hơn 0");

        var a4 = () => _sut.RecordPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 1_000_001m));
        (await a4.Should().ThrowAsync<BusinessException>())
            .WithMessage("Số tiền thanh toán vượt quá số tiền cần thanh toán");
    }

    [Fact]
    public async Task Paying_last_unpaid_invoice_of_expired_contract_ends_it_and_releases_room()
    {
        var s = await Seed(contractStatus: ContractStatus.EXPIRED);
        s.Room.Status = RoomStatus.OCCUPIED;
        await _db.SaveChangesAsync();

        await _sut.RecordPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 1_000_000m));

        var contract = await _db.Contracts.AsNoTracking().SingleAsync(c => c.Id == s.Contract.Id);
        contract.Status.Should().Be(ContractStatus.ENDED);
        (await _db.Rooms.AsNoTracking().SingleAsync(r => r.Id == s.Room.Id)).Status.Should().Be(RoomStatus.AVAILABLE);
        (await _db.ContractChangeLogs.AsNoTracking().Where(l => l.ContractId == s.Contract.Id).ToListAsync())
            .Should().ContainSingle(l => l.ChangeReason == "Đã tất toán công nợ sau khi hết hạn" && l.Actor == ChangeActor.SYSTEM);
    }

    [Fact]
    public async Task Partial_payment_keeps_expired_contract_expired()
    {
        var s = await Seed(contractStatus: ContractStatus.EXPIRED);
        s.Room.Status = RoomStatus.OCCUPIED;
        await _db.SaveChangesAsync();

        await _sut.RecordPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 400_000m));

        (await _db.Contracts.AsNoTracking().SingleAsync(c => c.Id == s.Contract.Id)).Status
            .Should().Be(ContractStatus.EXPIRED);
        (await _db.Rooms.AsNoTracking().SingleAsync(r => r.Id == s.Room.Id)).Status.Should().Be(RoomStatus.OCCUPIED);
    }

    [Fact]
    public async Task Expired_contract_with_another_unpaid_invoice_stays_expired()
    {
        var s = await Seed(contractStatus: ContractStatus.EXPIRED);
        _db.Invoices.Add(new Invoice
        {
            ContractId = s.Contract.Id, RoomId = s.Room.Id, PropertyId = s.Room.PropertyId, Code = "INV-2",
            Status = InvoiceStatus.OVERDUE, BillingPeriodStart = new DateOnly(2026, 2, 1),
            BillingPeriodEnd = new DateOnly(2026, 2, 28), DueDate = new DateOnly(2026, 2, 28),
            TotalAmount = 500_000m, RemainingAmount = 500_000m,
        });
        await _db.SaveChangesAsync();

        await _sut.RecordPaymentAsync(new RecordPaymentRequest(s.Invoice.Id, 1_000_000m));

        (await _db.Contracts.AsNoTracking().SingleAsync(c => c.Id == s.Contract.Id)).Status
            .Should().Be(ContractStatus.EXPIRED);
    }
}
