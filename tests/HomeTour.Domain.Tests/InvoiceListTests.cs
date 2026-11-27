using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Common.Paging;
using HomeTour.Application.Invoices;
using HomeTour.Application.Payments;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

public class InvoiceListTests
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
    private readonly PaymentService _payments;
    private Property _property = null!;
    private Room _room = null!;
    private Contract _contract = null!;

    public InvoiceListTests()
    {
        var user = new FakeUser(_me);
        _db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, user);
        var guard = new PropertyAccessGuard(_db, user);
        _sut = new InvoiceService(_db, guard, new FixedClock(new DateOnly(2026, 2, 10)),
            new InvoiceCreateTests.FakeCodes(), new MeterReadingWriter(_db));
        _payments = new PaymentService(_db, guard);
    }

    private async Task Seed()
    {
        _property = new Property { OwnerId = _me, Name = "Nhà A", Address = "addr", PaymentDate = 5 };
        _db.Properties.Add(_property);
        await _db.SaveChangesAsync();
        _room = new Room { PropertyId = _property.Id, Name = "Phòng 101", RentAmount = 1_000_000, DefaultPaymentDueDay = 5 };
        _db.Rooms.Add(_room);
        await _db.SaveChangesAsync();
        _contract = new Contract
        {
            PropertyId = _property.Id, RoomId = _room.Id, Code = "HD-77", Status = ContractStatus.ACTIVE,
            StartDate = new DateOnly(2026, 1, 1), RentAmountAgreed = 3_000_000, PaymentDueDay = 5,
        };
        _db.Contracts.Add(_contract);
        var client = new Client { OwnerId = _me, FullName = "Nguyễn Văn An", PhoneNumber = "0900000001" };
        _db.Clients.Add(client);
        await _db.SaveChangesAsync();
        _db.ContractClients.Add(new ContractClient
        {
            ContractId = _contract.Id, ClientId = client.Id, PropertyId = _property.Id, Name = "Nguyễn Văn An",
            IsLandlordClient = true,
        });
        await _db.SaveChangesAsync();
    }

    private async Task<Invoice> AddInvoice(string code, InvoiceStatus status, DateTime createdAt, DateOnly? due = null)
    {
        var inv = new Invoice
        {
            ContractId = _contract.Id, RoomId = _room.Id, PropertyId = _property.Id, Code = code, Status = status,
            CreatedAt = createdAt, BillingPeriodStart = new DateOnly(2026, 2, 1),
            BillingPeriodEnd = new DateOnly(2026, 2, 28), DueDate = due ?? new DateOnly(2026, 2, 28),
            TotalAmount = 1_000m, RemainingAmount = 1_000m,
        };
        _db.Invoices.Add(inv);
        await _db.SaveChangesAsync();
        return inv;
    }

    private static PagedQuery Q(params (string Key, string Value)[] filters)
    {
        var q = new PagedQuery();
        foreach (var (k, v) in filters) q.Filters[k] = v;
        return q;
    }

    private static readonly DateTime Jan = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Default_sort_is_createdAt_desc()
    {
        await Seed();
        await AddInvoice("A", InvoiceStatus.PENDING, Jan);
        await AddInvoice("B", InvoiceStatus.PENDING, Jan.AddDays(5));
        var page = await _sut.ListAsync(new PagedQuery());
        page.Items.Select(i => i.Code).Should().Equal("B", "A");
        page.Total.Should().Be(2);
    }

    [Fact]
    public async Task Filters_by_status_and_statuses()
    {
        await Seed();
        await AddInvoice("D", InvoiceStatus.DRAFT, Jan);
        await AddInvoice("P", InvoiceStatus.PENDING, Jan);
        await AddInvoice("O", InvoiceStatus.OVERDUE, Jan);

        (await _sut.ListAsync(Q(("status", "DRAFT")))).Items.Select(i => i.Code).Should().Equal("D");
        (await _sut.ListAsync(Q(("statuses", "PENDING,OVERDUE")))).Items.Select(i => i.Code)
            .Should().BeEquivalentTo("P", "O");
        (await _sut.ListAsync(Q(("statuses", "bogus")))).Total.Should().Be(3);
    }

    [Fact]
    public async Task Filters_by_contract_room_property_ids()
    {
        await Seed();
        await AddInvoice("A", InvoiceStatus.PENDING, Jan);
        (await _sut.ListAsync(Q(("contractId", _contract.Id.ToString())))).Total.Should().Be(1);
        (await _sut.ListAsync(Q(("contractId", Guid.NewGuid().ToString())))).Total.Should().Be(0);
        (await _sut.ListAsync(Q(("roomId", Guid.NewGuid().ToString())))).Total.Should().Be(0);
        (await _sut.ListAsync(Q(("propertyId", _property.Id.ToString())))).Total.Should().Be(1);
    }

    [Fact]
    public async Task Created_range_is_inclusive_by_day()
    {
        await Seed();
        // Vietnam day 2026-01-10 spans 2026-01-09T17:00Z (incl.) to 2026-01-10T17:00Z (excl.).
        await AddInvoice("before", InvoiceStatus.PENDING, new DateTime(2026, 1, 9, 16, 59, 0, DateTimeKind.Utc));
        await AddInvoice("start", InvoiceStatus.PENDING, new DateTime(2026, 1, 9, 17, 0, 0, DateTimeKind.Utc));
        await AddInvoice("end", InvoiceStatus.PENDING, new DateTime(2026, 1, 10, 16, 59, 0, DateTimeKind.Utc));
        await AddInvoice("after", InvoiceStatus.PENDING, new DateTime(2026, 1, 10, 17, 0, 0, DateTimeKind.Utc));

        var both = await _sut.ListAsync(Q(("createdFrom", "2026-01-10"), ("createdTo", "2026-01-10")));
        both.Items.Select(i => i.Code).Should().BeEquivalentTo("start", "end");
        (await _sut.ListAsync(Q(("createdFrom", "2026-01-10")))).Total.Should().Be(3);
        (await _sut.ListAsync(Q(("createdTo", "2026-01-10")))).Total.Should().Be(3);
    }

    [Fact]
    public async Task Overdue_excludes_paid_cancelled_draft_and_future_due()
    {
        await Seed();
        var past = new DateOnly(2026, 2, 9);
        await AddInvoice("pending-late", InvoiceStatus.PENDING, Jan, past);
        await AddInvoice("partial-late", InvoiceStatus.PARTIALLY_PAID, Jan, past);
        await AddInvoice("overdue-late", InvoiceStatus.OVERDUE, Jan, past);
        await AddInvoice("paid", InvoiceStatus.PAID, Jan, past);
        await AddInvoice("cancelled", InvoiceStatus.CANCELLED, Jan, past);
        await AddInvoice("draft", InvoiceStatus.DRAFT, Jan, past);
        await AddInvoice("due-today", InvoiceStatus.PENDING, Jan, new DateOnly(2026, 2, 10));

        var page = await _sut.ListAsync(Q(("overdue", "true")));
        page.Items.Select(i => i.Code).Should().BeEquivalentTo("pending-late", "partial-late", "overdue-late");
        (await _sut.ListAsync(Q(("overdue", "false")))).Total.Should().Be(7);
    }

    [Theory]
    [InlineData("inv-x1")]
    [InlineData("phòng 101")]
    [InlineData("hd-77")]
    [InlineData("văn an")]
    public async Task Search_matches_code_room_contract_and_tenant(string key)
    {
        await Seed();
        await AddInvoice("INV-X1", InvoiceStatus.PENDING, Jan);
        var q = new PagedQuery { GlobalKey = key };
        (await _sut.ListAsync(q)).Total.Should().Be(1);
        (await _sut.ListAsync(new PagedQuery { GlobalKey = "zzz" })).Total.Should().Be(0);
    }

    [Fact]
    public async Task Foreign_property_filter_is_forbidden()
    {
        await Seed();
        var other = new Property { OwnerId = Guid.NewGuid(), Name = "X", Address = "x", PaymentDate = 5 };
        _db.Properties.Add(other);
        await _db.SaveChangesAsync();
        var act = () => _sut.ListAsync(Q(("propertyId", other.Id.ToString())));
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task Detail_includes_contract_tenants_room_property_items_and_payments()
    {
        await Seed();
        var inv = await AddInvoice("INV-1", InvoiceStatus.PARTIALLY_PAID, Jan);
        _db.InvoiceItems.Add(new InvoiceItem
        {
            InvoiceId = inv.Id, PropertyId = _property.Id, Name = "Tiền phòng", Amount = 1_000m,
            Type = InvoiceItemType.ROOM_RENT,
        });
        _db.Payments.Add(new Payment
        {
            InvoiceId = inv.Id, PropertyId = _property.Id, PaymentDate = new DateOnly(2026, 2, 1), Amount = 400m,
            Type = PaymentType.IN,
        });
        await _db.SaveChangesAsync();

        var d = await _sut.GetAsync(inv.Id);
        d.Code.Should().Be("INV-1");
        d.Contract.Code.Should().Be("HD-77");
        d.Tenants.Should().ContainSingle().Which.Name.Should().Be("Nguyễn Văn An");
        d.Room.Name.Should().Be("Phòng 101");
        d.Property.Name.Should().Be("Nhà A");
        d.InvoiceItems.Should().ContainSingle().Which.Name.Should().Be("Tiền phòng");
        d.Payments.Should().ContainSingle().Which.Amount.Should().Be(400m);
    }

    [Fact]
    public async Task Detail_of_missing_or_foreign_invoice_is_not_found()
    {
        await Seed();
        var act = () => _sut.GetAsync(Guid.NewGuid());
        (await act.Should().ThrowAsync<NotFoundException>()).WithMessage("Hóa đơn không tồn tại");

        // Foreign owner's invoice is hidden by the ownership query filter.
        var foreign = new Property { OwnerId = Guid.NewGuid(), Name = "X", Address = "x", PaymentDate = 5 };
        _db.Properties.Add(foreign);
        await _db.SaveChangesAsync();
        var inv = new Invoice
        {
            ContractId = _contract.Id, RoomId = _room.Id, PropertyId = foreign.Id, Code = "F", Status = InvoiceStatus.PENDING,
            BillingPeriodStart = new DateOnly(2026, 2, 1), BillingPeriodEnd = new DateOnly(2026, 2, 28),
            DueDate = new DateOnly(2026, 2, 28),
        };
        _db.Invoices.Add(inv);
        await _db.SaveChangesAsync();
        var act2 = () => _sut.GetAsync(inv.Id);
        await act2.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Payment_list_and_by_invoice()
    {
        await Seed();
        var inv = await AddInvoice("INV-1", InvoiceStatus.PARTIALLY_PAID, Jan);
        var other = await AddInvoice("INV-2", InvoiceStatus.PARTIALLY_PAID, Jan);
        _db.Payments.AddRange(
            new Payment { InvoiceId = inv.Id, PropertyId = _property.Id, PaymentDate = new DateOnly(2026, 2, 1), Amount = 1m },
            new Payment { InvoiceId = other.Id, PropertyId = _property.Id, PaymentDate = new DateOnly(2026, 2, 2), Amount = 2m });
        await _db.SaveChangesAsync();

        (await _payments.ListAsync(new PagedQuery())).Total.Should().Be(2);
        (await _payments.ListAsync(Q(("invoiceId", inv.Id.ToString())))).Items.Should().ContainSingle();
        (await _payments.ListAsync(Q(("propertyId", _property.Id.ToString())))).Total.Should().Be(2);
        (await _payments.GetByInvoiceAsync(other.Id)).Should().ContainSingle().Which.Amount.Should().Be(2m);

        var act = () => _payments.GetByInvoiceAsync(Guid.NewGuid());
        (await act.Should().ThrowAsync<NotFoundException>()).WithMessage("Hóa đơn không tồn tại");
    }

    [Fact]
    public async Task Payment_update_and_delete_always_throw_exact_messages()
    {
        var upd = () => _payments.UpdateAsync(Guid.NewGuid());
        (await upd.Should().ThrowAsync<BusinessException>())
            .WithMessage("Payment đã tạo không thể chỉnh sửa. Vui lòng tạo một bút toán điều chỉnh khác nếu cần.");
        var del = () => _payments.DeleteAsync(Guid.NewGuid());
        (await del.Should().ThrowAsync<BusinessException>()).WithMessage("Payment đã tạo không thể xóa.");
    }
}
