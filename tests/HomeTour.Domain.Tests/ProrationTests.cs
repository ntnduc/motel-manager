using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;

namespace HomeTour.Domain.Tests;

public class ProrationTests
{
    private static readonly DateOnly Today = new(2026, 5, 10);

    private static decimal Rent(PreInvoiceResult? r)
        => r!.Items.Single(i => i.Type == InvoiceItemType.ROOM_RENT).Amount;

    [Fact]
    public void First_of_month_is_full_rent()
    {
        var r = PreInvoiceBuilder.Build(new(2026, 5, 1), 3_100_000m, 1m, true, Today);
        r!.PeriodStart.Should().Be(new DateOnly(2026, 5, 1));
        r.PeriodEnd.Should().Be(new DateOnly(2026, 5, 31));
        r.DueDate.Should().Be(new DateOnly(2026, 5, 11));
        Rent(r).Should().Be(3_100_000m);
        r.TotalAmount.Should().Be(3_100_001m);
    }

    [Fact]
    public void Mid_month_is_prorated()
    {
        // 17 occupied days of 31: 3,000,000 / 31 * 17 = 1,645,161.29 -> 1,645,161
        var r = PreInvoiceBuilder.Build(new(2026, 5, 15), 3_000_000m, 1m, true, Today);
        Rent(r).Should().Be(1_645_161m);
        r!.Items[0].Name.Should().Be("Tiền thuê");
    }

    [Fact]
    public void Feb_leap_year_uses_29_days()
    {
        // 2028-02-15: 15 occupied days of 29: 2,900,000 / 29 * 15 = 1,500,000
        var r = PreInvoiceBuilder.Build(new(2028, 2, 15), 2_900_000m, 1m, true, Today);
        r!.PeriodEnd.Should().Be(new DateOnly(2028, 2, 29));
        Rent(r).Should().Be(1_500_000m);
    }

    [Fact]
    public void Feb_non_leap_year_uses_28_days()
    {
        var r = PreInvoiceBuilder.Build(new(2027, 2, 15), 2_800_000m, 1m, true, Today);
        r!.PeriodEnd.Should().Be(new DateOnly(2027, 2, 28));
        Rent(r).Should().Be(1_400_000m);
    }

    [Fact]
    public void Last_day_is_one_day_of_rent()
    {
        var r = PreInvoiceBuilder.Build(new(2026, 5, 31), 3_100_000m, 1m, true, Today);
        Rent(r).Should().Be(100_000m);
    }

    [Fact]
    public void Prepaid_without_deposit_has_no_invoice()
        => PreInvoiceBuilder.Build(new(2026, 5, 1), 3_000_000m, 0, true, Today).Should().BeNull();

    [Fact]
    public void Not_prepaid_without_deposit_has_no_invoice()
        => PreInvoiceBuilder.Build(new(2026, 5, 1), 3_000_000m, 0, false, Today).Should().BeNull();

    [Fact]
    public void Deposit_only_when_not_prepaid()
    {
        var r = PreInvoiceBuilder.Build(new(2026, 5, 15), 3_000_000m, 1_000_000m, false, Today);
        var item = r!.Items.Single();
        item.Type.Should().Be(InvoiceItemType.DEPOSIT_CONTRACT);
        item.Name.Should().Be("Tiền cọc");
        r.TotalAmount.Should().Be(1_000_000m);
    }

    [Fact]
    public void Prepaid_with_deposit_has_both_lines()
    {
        var r = PreInvoiceBuilder.Build(new(2026, 5, 1), 3_000_000m, 500_000m, true, Today);
        r!.Items.Should().HaveCount(2);
        r.TotalAmount.Should().Be(3_500_000m);
    }
}
