using HomeTour.Application.Contracts;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;

namespace HomeTour.Domain.Tests;

public class ContractTransitionsTests
{
    [Fact]
    public void Applies_contract_and_room_status_and_returns_previous()
    {
        var contract = new Contract { Status = ContractStatus.DRAFT };
        var room = new Room { Status = RoomStatus.AVAILABLE };

        var previous = ContractTransitions.Apply(contract, room,
            new ContractOutcome(ContractStatus.ACTIVE, RoomStatus.OCCUPIED));

        previous.Should().Be(ContractStatus.DRAFT);
        contract.Status.Should().Be(ContractStatus.ACTIVE);
        room.Status.Should().Be(RoomStatus.OCCUPIED);
    }

    [Fact]
    public void Null_room_status_leaves_room_untouched()
    {
        var contract = new Contract { Status = ContractStatus.DRAFT };
        var room = new Room { Status = RoomStatus.MAINTENANCE };

        ContractTransitions.Apply(contract, room, new ContractOutcome(ContractStatus.PENDING_START, null));

        contract.Status.Should().Be(ContractStatus.PENDING_START);
        room.Status.Should().Be(RoomStatus.MAINTENANCE);
    }
}
