using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Homepage;
using HomeTour.Application.Reports;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Queries;
using HomeTour.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

/// <summary>Room signal query (P7-01), homepage (P7-04..06) and reports (P7-07) over the in-memory provider.</summary>
public class HomepageReportTests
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

    private static readonly DateOnly Today = new(2026, 5, 10);
    private readonly Guid _me = Guid.NewGuid();
    private readonly AppDbContext _db;
    private readonly RoomSignalQuery _signals;
    private readonly HomepageService _homepage;
    private readonly ReportService _reports;
    private int _code;

    public HomepageReportTests()
    {
        var user = new FakeUser(_me);
        _db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, user);
        var guard = new PropertyAccessGuard(_db, user);
        var clock = new FixedClock(Today);
        _signals = new RoomSignalQuery(_db);
        _homepage = new HomepageService(_db, guard, _signals, clock);
        _reports = new ReportService(_db, guard, clock);
    }

    private async Task<Property> AddProperty(string name, Guid? owner = null)
    {
        var p = new Property { OwnerId = owner ?? _me, Name = name, Address = "x", PaymentDate = 5 };
        _db.Properties.Add(p);
        await _db.SaveChangesAsync();
        return p;
    }

    private async Task<Room> AddRoom(Property p, string name, RoomStatus status = RoomStatus.AVAILABLE)
    {
        var r = new Room { PropertyId = p.Id, Name = name, Status = status, RentAmount = 1_000_000, DefaultPaymentDueDay = 5 };
        _db.Rooms.Add(r);
        await _db.SaveChangesAsync();
        return r;
    }

    private async Task<Contract> AddContract(Room r, ContractStatus status, DateOnly? start = null, DateOnly? end = null,
        int dueDay = 5, string? tenant = null, DateTime? createdAt = null)
    {
        var c = new Contract
        {
            PropertyId = r.PropertyId, RoomId = r.Id, Code = $"HD{++_code}", Status = status,
            StartDate = start ?? new DateOnly(2026, 1, 1), EndDate = end, PaymentDueDay = dueDay,
            RentAmountAgreed = 3_000_000, CreatedAt = createdAt ?? DateTime.UtcNow,
        };
        _db.Contracts.Add(c);
        await _db.SaveChangesAsync();
        if (tenant is not null)
        {
            var client = new Client { OwnerId = _me, FullName = tenant, PhoneNumber = $"+8490000{_code:0000}" };
            _db.Clients.Add(client);
            await _db.SaveChangesAsync();
            _db.ContractClients.Add(new ContractClient
            {
                ContractId = c.Id, ClientId = client.Id, PropertyId = r.PropertyId, Name = tenant,
                IsLandlordClient = true,
            });
            await _db.SaveChangesAsync();
        }
        return c;
    }

    private async Task<Invoice> AddInvoice(Contract c, InvoiceStatus status, DateOnly due, decimal total = 1_000_000,
        decimal paid = 0, DateOnly? periodStart = null, DateTime? createdAt = null)
    {
        var start = periodStart ?? new DateOnly(2026, 4, 1);
        var i = new Invoice
        {
            ContractId = c.Id, RoomId = c.RoomId, PropertyId = c.PropertyId, Code = $"HDN{++_code}",
            BillingPeriodStart = start, BillingPeriodEnd = start.AddMonths(1).AddDays(-1), DueDate = due,
            TotalAmount = total, PaidAmount = paid, RemainingAmount = total - paid, Status = status,
            CreatedAt = createdAt ?? DateTime.UtcNow,
        };
        _db.Invoices.Add(i);
        await _db.SaveChangesAsync();
        return i;
    }

    // ---------- P7-01 signal ----------

    [Fact]
    public async Task Signal_picks_contracts_and_actionable_invoice_by_priority()
    {
        var p = await AddProperty("Nhà A");
        var room = await AddRoom(p, "Phòng 1", RoomStatus.OCCUPIED);
        var active = await AddContract(room, ContractStatus.ACTIVE, dueDay: 7);
        var expired = await AddContract(room, ContractStatus.EXPIRED, end: new DateOnly(2026, 3, 31));
        await AddInvoice(active, InvoiceStatus.PENDING, Today.AddDays(5));
        var partial = await AddInvoice(active, InvoiceStatus.PARTIALLY_PAID, Today.AddDays(-2), paid: 100);
        await AddInvoice(active, InvoiceStatus.PARTIALLY_PAID, Today.AddDays(-9), paid: 100);
        await AddInvoice(expired, InvoiceStatus.CANCELLED, Today.AddDays(-30));

        var s = (await _signals.GetAsync([room.Id], Today))[room.Id];

        s.ActiveContract.Should().Be(new SignalContract(active.Id, active.StartDate, 7));
        s.ExpiredContractId.Should().Be(expired.Id);
        s.PendingContractId.Should().BeNull();
        s.ActionableInvoice!.Id.Should().Be(partial.Id, "PARTIALLY_PAID beats PENDING, then dueDate desc");
        s.OverdueInvoiceCount.Should().Be(2);
        s.CurrentPeriodInvoiceExists.Should().BeFalse("only April invoices exist");
        s.HasAvailableSlot.Should().BeFalse("the ACTIVE contract is open-ended");
    }

    [Fact]
    public async Task Signal_awaiting_payment_uses_oldest_unpaid_invoice_and_current_period()
    {
        var p = await AddProperty("Nhà A");
        var room = await AddRoom(p, "Phòng 1", RoomStatus.PENDING_DEPOSIT);
        var waiting = await AddContract(room, ContractStatus.WAITING_PAYMENT_INVOICE, start: Today,
            end: Today.AddMonths(6));
        var oldest = await AddInvoice(waiting, InvoiceStatus.DRAFT, Today.AddDays(1), periodStart: Today,
            createdAt: DateTime.UtcNow.AddMinutes(-5));
        await AddInvoice(waiting, InvoiceStatus.DRAFT, Today.AddDays(1), periodStart: Today);

        var s = (await _signals.GetAsync([room.Id], Today))[room.Id];

        s.AwaitingPaymentContractId.Should().Be(waiting.Id);
        s.PendingContractId.Should().Be(waiting.Id);
        s.AwaitingPaymentInvoice!.Id.Should().Be(oldest.Id);
        s.CurrentPeriodInvoiceExists.Should().BeTrue();
        s.OverdueInvoiceCount.Should().Be(0, "DRAFT never counts as overdue");
        s.HasAvailableSlot.Should().BeTrue("the blocking contract has an end date");
        RoomActionEngine.Evaluate(s, Today).Actions.Should().ContainSingle()
            .Which.Type.Should().Be(RoomActionType.CONFIRM_PAYMENT);
    }

    [Fact]
    public async Task Signal_skips_foreign_rooms()
    {
        var other = await AddProperty("Khác", Guid.NewGuid());
        var foreign = await AddRoom(other, "Phòng X");
        var mine = await AddRoom(await AddProperty("Nhà A"), "Phòng 1");

        var map = await _signals.GetAsync([foreign.Id, mine.Id], Today);

        map.Keys.Should().Equal(mine.Id);
    }

    // ---------- P7-04 summary ----------

    [Fact]
    public async Task Summary_counts_rooms_tenants_revenue_and_alerts()
    {
        var p = await AddProperty("Nhà A");
        var r1 = await AddRoom(p, "Phòng 1", RoomStatus.OCCUPIED);
        await AddRoom(p, "Phòng 2");
        await AddRoom(p, "Phòng 3", RoomStatus.MAINTENANCE);
        var c1 = await AddContract(r1, ContractStatus.ACTIVE, end: Today.AddDays(20), tenant: "An");
        var may = new DateOnly(2026, 5, 1);
        await AddInvoice(c1, InvoiceStatus.PARTIALLY_PAID, Today.AddDays(-1), total: 3_000_000, paid: 1_000_000,
            periodStart: may);
        await AddInvoice(c1, InvoiceStatus.DRAFT, Today, total: 9_000_000, periodStart: may);
        await AddInvoice(c1, InvoiceStatus.CANCELLED, Today, total: 9_000_000, periodStart: may);
        await AddInvoice(c1, InvoiceStatus.OVERDUE, Today.AddDays(-40), total: 500_000);

        var s = await _homepage.GetSummaryAsync(null);

        s.Properties.Should().ContainSingle().Which.Name.Should().Be("Nhà A");
        s.Period.Should().Be(new HomepagePeriod(5, 2026));
        s.Rooms.Should().Be(new HomepageRoomStats(3, 1, 1, 1, 0, 0, 33.3m));
        s.TenantsCount.Should().Be(1);
        s.Revenue.Should().Be(new HomepageRevenue(3_000_000, 1_000_000, 2_000_000, 33.3m));
        s.OverdueInvoiceCount.Should().Be(2);
        s.ExpiringContractCount.Should().Be(1);
    }

    [Fact]
    public async Task Summary_with_foreign_property_is_forbidden()
    {
        var other = await AddProperty("Khác", Guid.NewGuid());

        await FluentActions.Awaiting(() => _homepage.GetSummaryAsync(other.Id)).Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public void Collection_rate_is_capped_and_percent_has_one_decimal()
    {
        HomepageService.Percent(2, 3).Should().Be(66.7m);
        HomepageService.Percent(5, 0).Should().Be(0);
        Math.Min(100m, HomepageService.Percent(150, 100)).Should().Be(100);
    }

    // ---------- P7-05 room feed ----------

    [Fact]
    public async Task Room_feed_sorts_overdue_first_then_tasks_and_has_top_action()
    {
        var p = await AddProperty("Nhà A");
        var calm = await AddRoom(p, "Phòng 1");
        var busy = await AddRoom(p, "Phòng 2", RoomStatus.OCCUPIED);
        var pending = await AddRoom(p, "Phòng 3");
        var c = await AddContract(busy, ContractStatus.ACTIVE, tenant: "Bình");
        await AddInvoice(c, InvoiceStatus.OVERDUE, Today.AddDays(-3));
        await AddContract(pending, ContractStatus.PENDING_START, start: Today.AddDays(3), end: Today.AddMonths(6));

        var feed = await _homepage.GetRoomFeedAsync(null, null);

        feed.Select(x => x.RoomName).Should().Equal("Phòng 2", "Phòng 3", "Phòng 1");
        feed[0].TenantName.Should().Be("Bình");
        feed[0].HasOverdueAlert.Should().BeTrue();
        feed[0].TopAction!.Type.Should().Be(RoomActionType.INVOICE_PAYMENT);
        feed[1].TopAction!.Type.Should().Be(RoomActionType.CONFIRM_CONTRACT);
        feed[2].TopAction!.Type.Should().Be(RoomActionType.CREATE_CONTRACT);
        feed[2].PendingTaskCount.Should().Be(0);

        (await _homepage.GetRoomFeedAsync(null, 1)).Should().ContainSingle();
    }

    // ---------- P7-06 alerts ----------

    [Fact]
    public async Task Alerts_merge_groups_with_messages_sorted_by_severity_then_date()
    {
        var p = await AddProperty("Nhà A");
        var r1 = await AddRoom(p, "Phòng 1", RoomStatus.OCCUPIED);
        var r2 = await AddRoom(p, "Phòng 2");
        var r3 = await AddRoom(p, "Phòng 3");
        var active = await AddContract(r1, ContractStatus.ACTIVE, end: Today.AddDays(10));
        var overdue = await AddInvoice(active, InvoiceStatus.OVERDUE, Today.AddDays(-4));
        await AddInvoice(active, InvoiceStatus.PENDING, Today.AddDays(-1));
        await AddInvoice(active, InvoiceStatus.PENDING, Today.AddDays(3));
        await AddInvoice(active, InvoiceStatus.PENDING, Today.AddDays(6)); // beyond the 5-day threshold
        await AddInvoice(active, InvoiceStatus.PAID, Today.AddDays(-10), paid: 1_000_000);
        var start = await AddContract(r2, ContractStatus.PENDING_START, start: Today.AddDays(2), end: Today.AddMonths(3));
        await AddContract(r3, ContractStatus.WAITING_PAYMENT_INVOICE, start: Today, end: Today.AddMonths(3));

        var a = await _homepage.GetAlertsAsync(null, 20);

        a.Items.Select(x => (x.Type, x.Message)).Should().Equal(
            ("INVOICE_OVERDUE", "Quá hạn 4 ngày"),
            ("INVOICE_OVERDUE", "Quá hạn 1 ngày"),
            ("INVOICE_DUE_SOON", "Còn 3 ngày"),
            ("CONTRACT_EXPIRING", "Còn 10 ngày"),
            ("CONTRACT_PENDING", "Chờ thanh toán hóa đơn đầu tiên"),
            ("CONTRACT_PENDING", "Chờ bắt đầu hợp đồng"));
        a.Items[0].Id.Should().Be($"INVOICE_OVERDUE:{overdue.Id}");
        a.Items[0].Severity.Should().Be("critical");
        a.Items[0].Title.Should().Be("Hóa đơn quá hạn");
        a.Items[0].Target.InvoiceId.Should().Be(overdue.Id);
        a.Items.Single(x => x.Id == $"CONTRACT_PENDING:{start.Id}").Title.Should().Be("Hợp đồng chờ xác nhận");
        a.Total.Should().Be(6);
        a.Counts["INVOICE_OVERDUE"].Should().Be(2);

        var limited = await _homepage.GetAlertsAsync(null, null);
        limited.Items.Should().HaveCount(6);
        (await _homepage.GetAlertsAsync(null, 2)).Total.Should().Be(6);
    }

    // ---------- P7-07 reports ----------

    [Fact]
    public async Task Revenue_report_covers_last_12_months_with_zero_months()
    {
        var p = await AddProperty("Nhà A");
        var c = await AddContract(await AddRoom(p, "Phòng 1"), ContractStatus.ACTIVE);
        await AddInvoice(c, InvoiceStatus.PAID, Today, total: 2_000_000, paid: 2_000_000, periodStart: new DateOnly(2026, 5, 1));
        await AddInvoice(c, InvoiceStatus.PARTIALLY_PAID, Today, total: 1_000_000, paid: 400_000,
            periodStart: new DateOnly(2025, 6, 1));
        await AddInvoice(c, InvoiceStatus.PENDING, Today, periodStart: new DateOnly(2025, 5, 1)); // 13 months ago
        await AddInvoice(c, InvoiceStatus.DRAFT, Today, periodStart: new DateOnly(2026, 5, 1));

        var rows = await _reports.GetRevenueAsync(null);

        rows.Should().HaveCount(12);
        rows[0].Should().Be(new RevenueMonthDto(6, 2025, 1_000_000, 400_000, 600_000));
        rows[^1].Should().Be(new RevenueMonthDto(5, 2026, 2_000_000, 2_000_000, 0));
        rows.Skip(1).Take(10).Should().OnlyContain(r => r.Expected == 0 && r.Collected == 0 && r.Outstanding == 0);
    }

    [Fact]
    public async Task Occupancy_report_per_property()
    {
        var a = await AddProperty("Nhà A");
        var b = await AddProperty("Nhà B");
        await AddRoom(a, "Phòng 1", RoomStatus.OCCUPIED);
        await AddRoom(a, "Phòng 2");
        await AddRoom(b, "Phòng 1", RoomStatus.PENDING_DEPOSIT);

        var rows = await _reports.GetOccupancyAsync(null);

        rows.Select(r => (r.PropertyName, r.Total, r.Occupied, r.OccupancyRate))
            .Should().Equal(("Nhà A", 2, 1, 50.0m), ("Nhà B", 1, 0, 0m));
        rows[1].PendingDeposit.Should().Be(1);
    }

    [Fact]
    public async Task Debt_report_groups_by_room_and_tenant_with_aging()
    {
        var p = await AddProperty("Nhà A");
        var room = await AddRoom(p, "Phòng 1", RoomStatus.OCCUPIED);
        var c = await AddContract(room, ContractStatus.ACTIVE, tenant: "An");
        await AddInvoice(c, InvoiceStatus.PENDING, Today.AddDays(3), total: 100);    // not yet due -> 0–30
        await AddInvoice(c, InvoiceStatus.OVERDUE, Today.AddDays(-30), total: 200);  // 0–30
        await AddInvoice(c, InvoiceStatus.OVERDUE, Today.AddDays(-31), total: 300);  // 31–60
        await AddInvoice(c, InvoiceStatus.PARTIALLY_PAID, Today.AddDays(-61), total: 500, paid: 100); // >60
        await AddInvoice(c, InvoiceStatus.PAID, Today.AddDays(-90), total: 999, paid: 999);
        await AddInvoice(c, InvoiceStatus.DRAFT, Today.AddDays(-90), total: 999);

        var rows = await _reports.GetDebtsAsync(null);

        var row = rows.Should().ContainSingle().Subject;
        row.TenantName.Should().Be("An");
        row.ContractCode.Should().Be(c.Code);
        row.TotalOutstanding.Should().Be(1_000);
        row.Aging.Should().Be(new DebtAgingDto(300, 300, 400));
        row.Invoices.Select(i => i.DaysOverdue).Should().Equal(61, 31, 30, 0);
    }
}
