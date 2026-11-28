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

namespace HomeTour.Domain.Tests;

public class ContractConfirmPaymentTests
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
    private readonly Application.Contracts.ContractService _sut;

    public ContractConfirmPaymentTests()
    {
        var user = new FakeUser(_me);
        var clock = new FixedClock(new DateOnly(2026, 3, 10));
        _db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, user);
        var guard = new PropertyAccessGuard(_db, user);
        var logs = new ContractChangeLogWriter(_db);
        var mover = new PreInvoiceContractMover(_db, clock, logs);
        var payments = new InvoicePaymentService(_db, guard, clock, new MeterReadingWriter(_db), mover,
            new StatusSyncService(_db, clock, logs, NullLogger<StatusSyncService>.Instance));
        _sut = new Application.Contracts.ContractService(_db, guard, user, clock, null!, logs, payments, mover,
            new InvoiceService(_db, guard, clock, null!, new MeterReadingWriter(_db)));
    }

    private record Seeded(Invoice Invoice, Contract Contract, Room Room);

    private async Task<Seeded> Seed(ContractStatus contractStatus = ContractStatus.WAITING_PAYMENT_INVOICE,
        InvoiceStatus? invoiceStatus = InvoiceStatus.DRAFT, decimal total = 1_000_000m, DateOnly? start = null)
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
        var inv = new Invoice
        {
            ContractId = c.Id, RoomId = r.Id, PropertyId = p.Id, Code = "INV-1", Status = invoiceStatus ?? InvoiceStatus.DRAFT,
            BillingPeriodStart = new DateOnly(2026, 3, 1), BillingPeriodEnd = new DateOnly(2026, 3, 31),
            DueDate = new DateOnly(2026, 3, 31), TotalAmount = total, RemainingAmount = total,
        };
        if (invoiceStatus is not null) _db.Invoices.Add(inv);
        await _db.SaveChangesAsync();
        return new Seeded(inv, c, r);
    }

    [Fact]
    public async Task Wrong_contract_status_is_rejected()
    {
        var s = await Seed(ContractStatus.ACTIVE);
        var act = () => _sut.ConfirmPaymentAsync(s.Contract.Id, new ConfirmContractPaymentRequest());
        (await act.Should().ThrowAsync<BusinessException>())
            .WithMessage("Hợp đồng không ở trạng thái chờ xác nhận thanh toán");
    }

    [Fact]
    public async Task Missing_target_invoice_is_rejected()
    {
        var s = await Seed(invoiceStatus: InvoiceStatus.CANCELLED);
        var act = () => _sut.ConfirmPaymentAsync(s.Contract.Id, new ConfirmContractPaymentRequest());
        (await act.Should().ThrowAsync<BusinessException>()).WithMessage("Không tìm thấy hóa đơn cần thanh toán");
    }

    [Fact]
    public async Task Partial_payment_keeps_contract_waiting()
    {
        var s = await Seed();
        var dto = await _sut.ConfirmPaymentAsync(s.Contract.Id, new ConfirmContractPaymentRequest { PaidAmount = 100_000m });
        dto.Status.Should().Be(ContractStatus.WAITING_PAYMENT_INVOICE);
        (await _db.Invoices.FindAsync(s.Invoice.Id))!.Status.Should().Be(InvoiceStatus.PARTIALLY_PAID);
        (await _db.ContractChangeLogs.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Full_payment_by_default_activates_started_contract_with_single_log()
    {
        var s = await Seed();
        var dto = await _sut.ConfirmPaymentAsync(s.Contract.Id, new ConfirmContractPaymentRequest());

        dto.Status.Should().Be(ContractStatus.ACTIVE);
        (await _db.Invoices.FindAsync(s.Invoice.Id))!.Status.Should().Be(InvoiceStatus.PAID);
        (await _db.Rooms.FindAsync(s.Room.Id))!.Status.Should().Be(RoomStatus.OCCUPIED);
        var log = await _db.ContractChangeLogs.SingleAsync();
        log.ChangeType.Should().Be(ChangeType.STATUS_CHANGE);
        log.ChangeReason.Should().Be("Xác nhận thanh toán hóa đơn đầu tiên");
    }

    [Fact]
    public async Task Full_payment_of_future_contract_goes_pending_start()
    {
        var s = await Seed(start: new DateOnly(2026, 6, 1));
        var dto = await _sut.ConfirmPaymentAsync(s.Contract.Id, new ConfirmContractPaymentRequest());
        dto.Status.Should().Be(ContractStatus.PENDING_START);
        (await _db.Rooms.FindAsync(s.Room.Id))!.Status.Should().Be(RoomStatus.PENDING_DEPOSIT);
    }

    [Fact]
    public async Task Zero_remaining_marks_paid_and_moves_contract()
    {
        var s = await Seed(total: 0m);
        var dto = await _sut.ConfirmPaymentAsync(s.Contract.Id, new ConfirmContractPaymentRequest());

        dto.Status.Should().Be(ContractStatus.ACTIVE);
        (await _db.Invoices.FindAsync(s.Invoice.Id))!.Status.Should().Be(InvoiceStatus.PAID);
        (await _db.Payments.CountAsync()).Should().Be(0);
        (await _db.ContractChangeLogs.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Active_conflict_on_room_is_rejected()
    {
        var s = await Seed();
        _db.Contracts.Add(new Contract { PropertyId = s.Room.PropertyId, RoomId = s.Room.Id, Code = "C2",
            Status = ContractStatus.ACTIVE, StartDate = new DateOnly(2026, 1, 1) });
        await _db.SaveChangesAsync();

        var act = () => _sut.ConfirmPaymentAsync(s.Contract.Id, new ConfirmContractPaymentRequest());
        (await act.Should().ThrowAsync<BusinessException>())
            .WithMessage("Không thể kích hoạt hợp đồng vì đã có hợp đồng đang hoạt động cho phòng này");
    }
}
