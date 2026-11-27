using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;

namespace HomeTour.Domain.Tests;

public class StatusSyncRulesTests
{
    private static readonly DateOnly Today = new(2026, 5, 10);

    [Fact]
    public void Pending_past_due_is_overdue()
        => StatusSyncRules.ShouldMarkOverdue(InvoiceStatus.PENDING, Today.AddDays(-1), Today).Should().BeTrue();

    [Fact]
    public void Pending_due_today_is_not_overdue()
        => StatusSyncRules.ShouldMarkOverdue(InvoiceStatus.PENDING, Today, Today).Should().BeFalse();

    [Fact]
    public void Pending_due_in_future_is_not_overdue()
        => StatusSyncRules.ShouldMarkOverdue(InvoiceStatus.PENDING, Today.AddDays(1), Today).Should().BeFalse();

    [Theory]
    [InlineData(InvoiceStatus.PARTIALLY_PAID)]
    [InlineData(InvoiceStatus.DRAFT)]
    [InlineData(InvoiceStatus.PAID)]
    [InlineData(InvoiceStatus.OVERDUE)]
    [InlineData(InvoiceStatus.CANCELLED)]
    public void Other_statuses_are_never_marked_overdue(InvoiceStatus status)
        => StatusSyncRules.ShouldMarkOverdue(status, Today.AddDays(-30), Today).Should().BeFalse();

    [Fact]
    public void End_status_ended_when_no_unpaid()
        => StatusSyncRules.ResolveContractEndStatus(false).Should().Be(ContractStatus.ENDED);

    [Fact]
    public void End_status_expired_when_unpaid()
        => StatusSyncRules.ResolveContractEndStatus(true).Should().Be(ContractStatus.EXPIRED);

    [Fact]
    public void Room_after_end_reuses_release_rule()
    {
        StatusSyncRules.ResolveRoomAfterEnd(Today.AddDays(-5), Today, false, RoomStatus.OCCUPIED)
            .Should().Be(RoomStatus.AVAILABLE);
        StatusSyncRules.ResolveRoomAfterEnd(Today.AddDays(-5), Today, true, RoomStatus.OCCUPIED)
            .Should().Be(RoomStatus.OCCUPIED);
    }
}
