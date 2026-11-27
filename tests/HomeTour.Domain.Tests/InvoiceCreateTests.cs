using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Invoices;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

public class InvoiceCreateTests
{
    public class FakeCodes : ICodeGenerator
    {
        private int _n;
        public Task<string> NextAsync(string code, Guid propertyId, CancellationToken ct = default) =>
            Task.FromResult($"{code}-{++_n}");
    }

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

    public InvoiceCreateTests()
    {
        var user = new FakeUser(_me);
        _db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, user);
        _sut = new InvoiceService(_db, new PropertyAccessGuard(_db, user), new FixedClock(new DateOnly(2026, 2, 10)),
            new FakeCodes(), new MeterReadingWriter(_db));
    }

    private async Task<Contract> Seed(ContractStatus status = ContractStatus.ACTIVE, bool carryDebt = false)
    {
        var p = new Property { OwnerId = _me, Name = "P", Address = "x", PaymentDate = 5 };
        _db.Properties.Add(p);
        await _db.SaveChangesAsync();
        var r = new Room { PropertyId = p.Id, Name = "R1", RentAmount = 1_000_000, DefaultPaymentDueDay = 5 };
        _db.Rooms.Add(r);
        await _db.SaveChangesAsync();
        var c = new Contract
        {
            PropertyId = p.Id, RoomId = r.Id, Code = "C1", Status = status, CarryDebtToNextInvoice = carryDebt,
            StartDate = new DateOnly(2026, 1, 1), RentAmountAgreed = 3_000_000, PaymentDueDay = 5,
        };
        _db.Contracts.Add(c);
        await _db.SaveChangesAsync();
        return c;
    }

    private static CreateInvoiceRequest Req(Contract c, IReadOnlyList<InvoiceItemDto>? items = null,
        bool draft = false, bool pass = false, int month = 2) =>
        new(c.Id, c.RoomId, c.PropertyId, new DateOnly(2026, month, 1), new DateOnly(2026, month, 28),
            new DateOnly(2026, month, 28),
            items ?? [new InvoiceItemDto(null, "Tiền phòng", 3_000_000m, InvoiceItemType.ROOM_RENT, null, null, null, null, null)],
            null, pass, draft);

    private async Task<Invoice> SeedInvoice(Contract c, InvoiceStatus status, int month, decimal remaining,
        decimal carried = 0m, string code = "INV-OLD")
    {
        var inv = new Invoice
        {
            ContractId = c.Id, RoomId = c.RoomId, PropertyId = c.PropertyId, Code = code, Status = status,
            BillingPeriodStart = new DateOnly(2026, month, 1), BillingPeriodEnd = new DateOnly(2026, month, 28),
            DueDate = new DateOnly(2026, month, 28), TotalAmount = remaining, RemainingAmount = remaining,
            CarriedOverAmount = carried,
        };
        _db.Invoices.Add(inv);
        await _db.SaveChangesAsync();
        return inv;
    }

    private async Task<ContractService> SeedMeter(Contract c, decimal reading)
    {
        var s = new ContractService { ContractId = c.Id, PropertyId = c.PropertyId, Name = "Điện", Price = 3500,
            CalculationMethod = ServiceCalculationMethod.PER_UNIT_SIMPLE, HelperValue = reading };
        _db.ContractServices.Add(s);
        await _db.SaveChangesAsync();
        return s;
    }

    private static InvoiceItemDto MeterLine(ContractService s, decimal newReading, decimal clientAmount = 999m) =>
        new(null, s.Name, clientAmount, InvoiceItemType.SERVICE_FEE, s.Id, null, null, newReading, null);

    [Fact]
    public async Task Missing_or_mismatched_contract_is_rejected()
    {
        var c = await Seed();
        var act = () => _sut.CreateAsync(Req(c) with { RoomId = Guid.NewGuid() });
        (await act.Should().ThrowAsync<BusinessException>()).WithMessage("Hợp đồng không tồn tại");
    }

    [Fact]
    public async Task Inactive_contract_is_rejected()
    {
        var c = await Seed(ContractStatus.EXPIRED);
        var act = () => _sut.CreateAsync(Req(c));
        (await act.Should().ThrowAsync<BusinessException>()).WithMessage("Hợp đồng không hoạt động");
    }

    [Fact]
    public async Task Second_invoice_in_same_month_is_rejected_but_cancelled_one_is_ignored()
    {
        var c = await Seed();
        await SeedInvoice(c, InvoiceStatus.CANCELLED, 2, 100);
        await _sut.CreateAsync(Req(c));

        var act = () => _sut.CreateAsync(Req(c));
        (await act.Should().ThrowAsync<BusinessException>()).WithMessage("Hợp đồng đã có hóa đơn cho kỳ này");
    }

    [Fact]
    public async Task Service_lines_are_recomputed_and_client_amount_ignored()
    {
        var c = await Seed();
        var meter = await SeedMeter(c, 100);

        var dto = await _sut.CreateAsync(Req(c, [
            new InvoiceItemDto(null, "Tiền phòng", 3_000_000m, InvoiceItemType.ROOM_RENT, null, null, null, null, null),
            MeterLine(meter, 110)]));

        dto.InvoiceItems.Single(i => i.Type == InvoiceItemType.SERVICE_FEE).Amount.Should().Be(35_000m);
        dto.TotalAmount.Should().Be(3_035_000m);
        dto.RemainingAmount.Should().Be(3_035_000m);
        dto.Status.Should().Be(InvoiceStatus.PENDING);
        dto.Code.Should().StartWith("INVOICE-");
    }

    [Fact]
    public async Task Meter_reading_below_old_is_rejected_with_exact_message()
    {
        var c = await Seed();
        var meter = await SeedMeter(c, 100);
        var act = () => _sut.CreateAsync(Req(c, [MeterLine(meter, 90)]));
        (await act.Should().ThrowAsync<BusinessException>()).WithMessage("Chỉ số mới phải lớn hơn hoặc bằng chỉ số cũ");
    }

    [Fact]
    public async Task Pending_invoice_writes_meter_back_but_draft_does_not()
    {
        var c = await Seed();
        var meter = await SeedMeter(c, 100);

        var draft = await _sut.CreateAsync(Req(c, [MeterLine(meter, 110)], draft: true));
        draft.Status.Should().Be(InvoiceStatus.DRAFT);
        (await _db.ContractServices.FindAsync(meter.Id))!.HelperValue.Should().Be(100m);

        await _sut.CreateAsync(Req(c, [MeterLine(meter, 120)], month: 3));
        (await _db.ContractServices.FindAsync(meter.Id))!.HelperValue.Should().Be(120m);
    }

    [Fact]
    public async Task Previous_carried_over_amount_is_always_added_with_metadata()
    {
        var c = await Seed();
        var prev = await SeedInvoice(c, InvoiceStatus.PAID, 1, 0, carried: 500_000m, code: "INV-PREV");

        var dto = await _sut.CreateAsync(Req(c));

        dto.PreInvoiceId.Should().Be(prev.Id);
        dto.TotalAmount.Should().Be(3_500_000m);
        var line = await _db.InvoiceItems.SingleAsync(i => i.Name == "Nợ hóa đơn: INV-PREV");
        line.Amount.Should().Be(500_000m);
        line.Metadata.Should().Contain("CARRY_OVER_DEBT");
    }

    [Fact]
    public async Task Remaining_debt_is_added_only_when_contract_carries_debt()
    {
        var c = await Seed(carryDebt: true);
        await SeedInvoice(c, InvoiceStatus.PARTIALLY_PAID, 1, 200_000m, code: "INV-PREV");
        var dto = await _sut.CreateAsync(Req(c));
        dto.TotalAmount.Should().Be(3_200_000m);
        dto.RemainingAmount.Should().Be(3_200_000m);

        var c2 = await Seed(carryDebt: false);
        var prev2 = await SeedInvoice(c2, InvoiceStatus.PARTIALLY_PAID, 1, 200_000m);
        var dto2 = await _sut.CreateAsync(Req(c2));
        dto2.TotalAmount.Should().Be(3_000_000m);
        dto2.PreInvoiceId.Should().Be(prev2.Id);
    }

    [Fact]
    public async Task Pass_pre_invoice_skips_carry_over()
    {
        var c = await Seed();
        await SeedInvoice(c, InvoiceStatus.PAID, 1, 0, carried: 500_000m);
        var dto = await _sut.CreateAsync(Req(c, pass: true));
        dto.PreInvoiceId.Should().BeNull();
        dto.TotalAmount.Should().Be(3_000_000m);
    }
}
