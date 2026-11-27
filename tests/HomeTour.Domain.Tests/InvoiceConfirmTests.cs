using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Invoices;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

public class InvoiceConfirmTests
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

    public InvoiceConfirmTests()
    {
        var user = new FakeUser(_me);
        _db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, user);
        _sut = new InvoiceService(_db, new PropertyAccessGuard(_db, user), new FixedClock(new DateOnly(2026, 2, 10)),
            new InvoiceCreateTests.FakeCodes(), new MeterReadingWriter(_db));
    }

    private record Seeded(Invoice Invoice, ContractService Meter, InvoiceItem Rent, InvoiceItem Fee, InvoiceItem Debt);

    private async Task<Seeded> Seed(InvoiceStatus status = InvoiceStatus.DRAFT, decimal paid = 0m)
    {
        var p = new Property { OwnerId = _me, Name = "P", Address = "x", PaymentDate = 5 };
        _db.Properties.Add(p);
        await _db.SaveChangesAsync();
        var r = new Room { PropertyId = p.Id, Name = "R1", RentAmount = 1_000_000, DefaultPaymentDueDay = 5 };
        _db.Rooms.Add(r);
        await _db.SaveChangesAsync();
        var c = new Contract
        {
            PropertyId = p.Id, RoomId = r.Id, Code = "C1", Status = ContractStatus.ACTIVE,
            StartDate = new DateOnly(2026, 1, 1), RentAmountAgreed = 3_000_000, PaymentDueDay = 5,
        };
        _db.Contracts.Add(c);
        var meter = new ContractService { ContractId = c.Id, PropertyId = p.Id, Name = "Điện", Price = 3500,
            CalculationMethod = ServiceCalculationMethod.PER_UNIT_SIMPLE, HelperValue = 100 };
        _db.ContractServices.Add(meter);
        var inv = new Invoice
        {
            ContractId = c.Id, RoomId = r.Id, PropertyId = p.Id, Code = "INV-1", Status = status,
            BillingPeriodStart = new DateOnly(2026, 2, 1), BillingPeriodEnd = new DateOnly(2026, 2, 28),
            DueDate = new DateOnly(2026, 2, 28), TotalAmount = 3_535_000m, PaidAmount = paid,
            RemainingAmount = 3_535_000m - paid,
        };
        _db.Invoices.Add(inv);
        var rent = new InvoiceItem { InvoiceId = inv.Id, PropertyId = p.Id, Name = "Tiền phòng", Amount = 3_000_000m,
            Type = InvoiceItemType.ROOM_RENT };
        var fee = new InvoiceItem { InvoiceId = inv.Id, PropertyId = p.Id, Name = "Điện", Amount = 35_000m,
            Type = InvoiceItemType.SERVICE_FEE, ContractServiceId = meter.Id,
            CalculationMethod = ServiceCalculationMethod.PER_UNIT_SIMPLE, HelperValue = 110, OldHelperValue = 100 };
        var debt = new InvoiceItem { InvoiceId = inv.Id, PropertyId = p.Id, Name = "Nợ hóa đơn: X", Amount = 500_000m,
            Type = InvoiceItemType.OTHER, Metadata = InvoiceMetadata.CarryOverDebt(Guid.NewGuid()) };
        _db.InvoiceItems.AddRange(rent, fee, debt);
        await _db.SaveChangesAsync();
        return new Seeded(inv, meter, rent, fee, debt);
    }

    [Fact]
    public async Task Confirm_draft_becomes_pending_and_writes_meter_back()
    {
        var s = await Seed();
        var dto = await _sut.ConfirmAsync(s.Invoice.Id);
        dto.Status.Should().Be(InvoiceStatus.PENDING);
        (await _db.ContractServices.FindAsync(s.Meter.Id))!.HelperValue.Should().Be(110m);
    }

    [Fact]
    public async Task Confirm_pending_is_noop_and_other_statuses_are_rejected()
    {
        var s = await Seed(InvoiceStatus.PENDING);
        (await _sut.ConfirmAsync(s.Invoice.Id)).Status.Should().Be(InvoiceStatus.PENDING);
        (await _db.ContractServices.FindAsync(s.Meter.Id))!.HelperValue.Should().Be(100m);

        var paid = await Seed(InvoiceStatus.PAID);
        var act = () => _sut.ConfirmAsync(paid.Invoice.Id);
        (await act.Should().ThrowAsync<BusinessException>())
            .WithMessage("Chỉ hóa đơn ở trạng thái nháp mới có thể xác nhận");
    }

    [Fact]
    public async Task Edit_recomputes_lines_and_totals()
    {
        var s = await Seed(paid: 100_000m);
        var dto = await _sut.UpdateItemsAsync(new UpdateInvoiceItemsRequest(s.Invoice.Id, [
            new UpdateInvoiceItemInput(s.Rent.Id, Amount: 2_000_000m),
            new UpdateInvoiceItemInput(s.Fee.Id, Amount: 1m, HelperValue: 120m)]));

        dto.InvoiceItems.Single(i => i.Id == s.Fee.Id).Amount.Should().Be(70_000m);
        dto.TotalAmount.Should().Be(2_570_000m);
        dto.RemainingAmount.Should().Be(2_470_000m);
    }

    [Fact]
    public async Task Edit_rejects_carry_debt_line_and_non_draft()
    {
        var s = await Seed();
        var act = () => _sut.UpdateItemsAsync(new UpdateInvoiceItemsRequest(s.Invoice.Id,
            [new UpdateInvoiceItemInput(s.Debt.Id, Amount: 1m)]));
        await act.Should().ThrowAsync<BusinessException>();

        var pending = await Seed(InvoiceStatus.PENDING);
        var act2 = () => _sut.UpdateItemsAsync(new UpdateInvoiceItemsRequest(pending.Invoice.Id,
            [new UpdateInvoiceItemInput(pending.Rent.Id, Amount: 1m)]));
        (await act2.Should().ThrowAsync<BusinessException>())
            .WithMessage("Chỉ hóa đơn ở trạng thái nháp mới có thể cập nhật khoản mục");
    }

    [Fact]
    public async Task Edit_meter_below_old_reading_is_rejected()
    {
        var s = await Seed();
        var act = () => _sut.UpdateItemsAsync(new UpdateInvoiceItemsRequest(s.Invoice.Id,
            [new UpdateInvoiceItemInput(s.Fee.Id, HelperValue: 90m)]));
        (await act.Should().ThrowAsync<BusinessException>()).WithMessage("Chỉ số mới phải lớn hơn hoặc bằng chỉ số cũ");
    }
}
