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

public class ContractCancelPreInvoiceTests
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

    public ContractCancelPreInvoiceTests()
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
        var invoices = new InvoiceService(_db, guard, clock, null!, new MeterReadingWriter(_db));
        _sut = new Application.Contracts.ContractService(_db, guard, user, clock, null!, logs, payments, mover, invoices);
    }

    private record Seeded(Invoice Invoice, Contract Contract, Room Room);

    private async Task<Seeded> Seed(ContractStatus contractStatus = ContractStatus.WAITING_PAYMENT_INVOICE,
        InvoiceStatus? invoiceStatus = InvoiceStatus.DRAFT, DateOnly? start = null)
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
            DueDate = new DateOnly(2026, 3, 31), TotalAmount = 1_000_000m, RemainingAmount = 1_000_000m,
        };
        if (invoiceStatus is not null) _db.Invoices.Add(inv);
        await _db.SaveChangesAsync();
        return new Seeded(inv, c, r);
    }

    [Fact]
    public async Task Missing_reason_is_rejected()
    {
        var s = await Seed();
        var act = () => _sut.CancelPreInvoiceAsync(s.Contract.Id, new CancelPreInvoiceRequest { Reason = "  " });
        (await act.Should().ThrowAsync<BusinessException>()).WithMessage("Vui lòng nhập lý do hủy hóa đơn");
    }

    [Fact]
    public async Task Wrong_contract_status_is_rejected()
    {
        var s = await Seed(ContractStatus.ACTIVE);
        var act = () => _sut.CancelPreInvoiceAsync(s.Contract.Id, new CancelPreInvoiceRequest { Reason = "x" });
        (await act.Should().ThrowAsync<BusinessException>())
            .WithMessage("Hợp đồng không ở trạng thái chờ xác nhận thanh toán");
    }

    [Fact]
    public async Task Missing_draft_invoice_is_rejected()
    {
        var s = await Seed(invoiceStatus: InvoiceStatus.PENDING);
        var act = () => _sut.CancelPreInvoiceAsync(s.Contract.Id, new CancelPreInvoiceRequest { Reason = "x" });
        (await act.Should().ThrowAsync<BusinessException>()).WithMessage("Không tìm thấy hóa đơn nháp để hủy");
    }

    [Fact]
    public async Task Success_cancels_invoice_activates_contract_and_writes_single_invoice_cancel_log()
    {
        var s = await Seed();
        var dto = await _sut.CancelPreInvoiceAsync(s.Contract.Id, new CancelPreInvoiceRequest { Reason = "Khách đổi ý" });

        dto.Status.Should().Be(ContractStatus.ACTIVE);
        var inv = (await _db.Invoices.FindAsync(s.Invoice.Id))!;
        inv.Status.Should().Be(InvoiceStatus.CANCELLED);
        inv.Notes.Should().Contain("Lý do hủy: Khách đổi ý");
        (await _db.Rooms.FindAsync(s.Room.Id))!.Status.Should().Be(RoomStatus.OCCUPIED);

        var log = await _db.ContractChangeLogs.SingleAsync();
        log.ChangeType.Should().Be(ChangeType.INVOICE_CANCEL);
        log.ChangeReason.Should().Be("Khách đổi ý");
        log.Metadata.Should().Contain(s.Invoice.Id.ToString()).And.Contain("INV-1");
    }

    [Fact]
    public async Task Future_contract_goes_pending_start()
    {
        var s = await Seed(start: new DateOnly(2026, 6, 1));
        var dto = await _sut.CancelPreInvoiceAsync(s.Contract.Id, new CancelPreInvoiceRequest { Reason = "x" });
        dto.Status.Should().Be(ContractStatus.PENDING_START);
        (await _db.Rooms.FindAsync(s.Room.Id))!.Status.Should().Be(RoomStatus.PENDING_DEPOSIT);
    }

    [Fact]
    public async Task Confirm_payment_still_writes_status_change_log()
    {
        var s = await Seed();
        await _sut.ConfirmPaymentAsync(s.Contract.Id, new ConfirmContractPaymentRequest());
        var log = await _db.ContractChangeLogs.SingleAsync();
        log.ChangeType.Should().Be(ChangeType.STATUS_CHANGE);
        log.ChangeReason.Should().Be("Xác nhận thanh toán hóa đơn đầu tiên");
        log.Metadata.Should().BeNull();
    }
}
