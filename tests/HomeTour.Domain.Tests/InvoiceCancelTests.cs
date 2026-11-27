using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Invoices;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

public class InvoiceCancelTests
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
    private readonly InvoiceService _sut;

    public InvoiceCancelTests()
    {
        var user = new FakeUser(_me);
        _db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, user);
        _sut = new InvoiceService(_db, new PropertyAccessGuard(_db, user), new FixedClock(new DateOnly(2026, 2, 10)),
            new InvoiceCreateTests.FakeCodes(), new MeterReadingWriter(_db));
    }

    private async Task<(Contract Contract, Invoice First, Invoice Second)> Seed(
        InvoiceStatus status = InvoiceStatus.DRAFT, decimal paid = 0m,
        ContractStatus contractStatus = ContractStatus.ACTIVE, string? notes = null)
    {
        var p = new Property { OwnerId = _me, Name = "P", Address = "x", PaymentDate = 5 };
        _db.Properties.Add(p);
        await _db.SaveChangesAsync();
        var r = new Room { PropertyId = p.Id, Name = "R1", RentAmount = 1_000_000, DefaultPaymentDueDay = 5 };
        _db.Rooms.Add(r);
        await _db.SaveChangesAsync();
        var c = new Contract
        {
            PropertyId = p.Id, RoomId = r.Id, Code = "C1", Status = contractStatus,
            StartDate = new DateOnly(2026, 1, 1), RentAmountAgreed = 3_000_000, PaymentDueDay = 5,
        };
        _db.Contracts.Add(c);
        Invoice Make(string code, DateTime created, InvoiceStatus st, decimal pd, string? n) => new()
        {
            ContractId = c.Id, RoomId = r.Id, PropertyId = p.Id, Code = code, Status = st, CreatedAt = created,
            BillingPeriodStart = new DateOnly(2026, 2, 1), BillingPeriodEnd = new DateOnly(2026, 2, 28),
            DueDate = new DateOnly(2026, 2, 28), TotalAmount = 1_000m, PaidAmount = pd, RemainingAmount = 1_000m - pd,
            Notes = n,
        };
        var first = Make("INV-1", new DateTime(2026, 1, 1), status, paid, notes);
        var second = Make("INV-2", new DateTime(2026, 2, 1), InvoiceStatus.DRAFT, 0m, null);
        _db.Invoices.AddRange(first, second);
        await _db.SaveChangesAsync();
        return (c, first, second);
    }

    [Fact]
    public async Task Cancel_sets_status_and_appends_reason()
    {
        var s = await Seed(InvoiceStatus.PENDING, notes: "ghi chú");
        var dto = await _sut.CancelAsync(new CancelInvoiceRequest(s.First.Id, "nhập sai"));
        dto.Status.Should().Be(InvoiceStatus.CANCELLED);
        dto.Notes.Should().Be("ghi chú\nLý do hủy: nhập sai");

        var s2 = await Seed();
        (await _sut.CancelAsync(new CancelInvoiceRequest(s2.First.Id, "x"))).Notes.Should().Be("Lý do hủy: x");
    }

    [Fact]
    public async Task Cancel_rejects_paid_and_wrong_status()
    {
        var paid = await Seed(InvoiceStatus.PENDING, paid: 10m);
        var act = () => _sut.CancelAsync(new CancelInvoiceRequest(paid.First.Id, "x"));
        (await act.Should().ThrowAsync<BusinessException>()).WithMessage("Hóa đơn đã có thanh toán, không thể hủy");

        var done = await Seed(InvoiceStatus.PAID);
        var act2 = () => _sut.CancelAsync(new CancelInvoiceRequest(done.First.Id, "x"));
        (await act2.Should().ThrowAsync<BusinessException>())
            .WithMessage("Chỉ hóa đơn nháp hoặc chờ thanh toán mới có thể hủy");
    }

    [Fact]
    public async Task Cancel_first_invoice_of_waiting_contract_is_rejected_unless_contract_flow()
    {
        var s = await Seed(contractStatus: ContractStatus.WAITING_PAYMENT_INVOICE);
        var act = () => _sut.CancelAsync(new CancelInvoiceRequest(s.First.Id, "x"));
        (await act.Should().ThrowAsync<BusinessException>()).WithMessage(
            "Hóa đơn đầu tiên của hợp đồng đang chờ thanh toán chỉ có thể hủy trong luồng hợp đồng");

        // A later invoice is not the first one.
        (await _sut.CancelAsync(new CancelInvoiceRequest(s.Second.Id, "x"))).Status.Should().Be(InvoiceStatus.CANCELLED);

        var dto = await _sut.CancelCoreAsync(s.First, "luồng hợp đồng", fromContractFlow: true);
        dto.Status.Should().Be(InvoiceStatus.CANCELLED);
    }

    [Fact]
    public void Validator_requires_reason()
    {
        var r = new CancelInvoiceRequestValidator().Validate(new CancelInvoiceRequest(Guid.NewGuid(), " "));
        r.Errors.Should().ContainSingle(e => e.ErrorMessage == "Vui lòng nhập lý do hủy hóa đơn");
    }
}
