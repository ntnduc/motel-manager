using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;

namespace HomeTour.Domain.Tests;

public class RoomReleaseTests
{
    private static readonly DateOnly Today = new(2026, 5, 10);

    [Theory]
    [InlineData(RoomStatus.OCCUPIED)]
    [InlineData(RoomStatus.PENDING_DEPOSIT)]
    public void Started_no_other_active_releases(RoomStatus current)
        => ContractRules.ResolveRoomAfterRelease(Today, Today, false, current).Should().Be(RoomStatus.AVAILABLE);

    [Theory]
    [InlineData(RoomStatus.OCCUPIED)]
    [InlineData(RoomStatus.PENDING_DEPOSIT)]
    public void Not_started_keeps_status(RoomStatus current)
        => ContractRules.ResolveRoomAfterRelease(Today.AddDays(1), Today, false, current).Should().Be(current);

    [Theory]
    [InlineData(RoomStatus.OCCUPIED)]
    [InlineData(RoomStatus.PENDING_DEPOSIT)]
    public void Other_active_contract_keeps_status(RoomStatus current)
        => ContractRules.ResolveRoomAfterRelease(Today, Today, true, current).Should().Be(current);

    [Theory]
    [InlineData(RoomStatus.MAINTENANCE)]
    [InlineData(RoomStatus.UNAVAILABLE)]
    [InlineData(RoomStatus.AVAILABLE)]
    public void Other_room_statuses_never_touched(RoomStatus current)
        => ContractRules.ResolveRoomAfterRelease(Today.AddDays(-5), Today, false, current).Should().Be(current);
}
