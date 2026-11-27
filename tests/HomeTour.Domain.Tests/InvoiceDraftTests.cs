using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Invoices;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

public class InvoiceDraftTests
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

    public InvoiceDraftTests()
    {
        var user = new FakeUser(_me);
        _db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, user);
        _sut = new InvoiceService(_db, new PropertyAccessGuard(_db, user), new FixedClock(new DateOnly(2026, 2, 10)),
            new InvoiceCreateTests.FakeCodes(), new MeterReadingWriter(_db));
    }

    private async Task<Contract> Seed(int dueDay)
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
            StartDate = new DateOnly(2026, 1, 1), RentAmountAgreed = 3_000_000, PaymentDueDay = dueDay,
        };
        _db.Contracts.Add(c);
        await _db.SaveChangesAsync();
        return c;
    }

    [Fact]
    public async Task Draft_has_rent_line_and_enabled_service_lines_with_old_reading()
    {
        var c = await Seed(15);
        _db.ContractServices.AddRange(
            new ContractService { ContractId = c.Id, PropertyId = c.PropertyId, Name = "Điện", Price = 3500,
                CalculationMethod = ServiceCalculationMethod.PER_UNIT_SIMPLE, HelperValue = 120 },
            new ContractService { ContractId = c.Id, PropertyId = c.PropertyId, Name = "Rác", Price = 20000,
                CalculationMethod = ServiceCalculationMethod.FIXED_PER_ROOM },
            new ContractService { ContractId = c.Id, PropertyId = c.PropertyId, Name = "Tắt", Price = 1,
                CalculationMethod = ServiceCalculationMethod.FIXED_PER_ROOM, IsEnabled = false });
        await _db.SaveChangesAsync();

        var d = await _sut.GetDraftForContractAsync(c.Id);

        d.InvoiceItems.Should().HaveCount(3);
        d.InvoiceItems[0].Should().Match<InvoiceItemDto>(i =>
            i.Name == "Tiền phòng" && i.Type == InvoiceItemType.ROOM_RENT && i.Amount == 3_000_000m);
        var meter = d.InvoiceItems.Single(i => i.Name == "Điện");
        meter.OldHelperValue.Should().Be(120m);
        meter.Amount.Should().Be(0m);
        d.InvoiceItems.Single(i => i.Name == "Rác").Amount.Should().Be(20000m);
        d.TotalAmount.Should().Be(3_020_000m);
        d.BillingPeriodStart.Should().Be(new DateOnly(2026, 2, 10));
        d.BillingPeriodEnd.Should().Be(new DateOnly(2026, 3, 10));
        d.DueDate.Should().Be(new DateOnly(2026, 2, 15));
    }

    [Theory]
    [InlineData(31, 2026, 2, 10, 2026, 2, 28)]
    [InlineData(5, 2026, 2, 10, 2026, 2, 10)]
    public void DueDate_is_clamped_and_not_before_today(int dueDay, int y, int m, int d, int ey, int em, int ed) =>
        InvoiceService.ResolveDueDate(new DateOnly(y, m, d), dueDay).Should().Be(new DateOnly(ey, em, ed));

    [Fact]
    public async Task Unknown_contract_throws_not_found()
    {
        var act = () => _sut.GetDraftForContractAsync(Guid.NewGuid());
        await act.Should().ThrowAsync<NotFoundException>();
    }
}
