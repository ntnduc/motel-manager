using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;

namespace HomeTour.Application.Contracts;

/// <summary>Shared helper that applies a decided <see cref="ContractOutcome"/> to a contract and its room.</summary>
public static class ContractTransitions
{
    /// <summary>
    /// Sets the contract status and, when the outcome carries one, the room status (null = room untouched).
    /// Returns the contract's previous status so callers can write the change log. Does not save.
    /// </summary>
    public static ContractStatus Apply(Contract contract, Room room, ContractOutcome outcome)
    {
        var previous = contract.Status;
        contract.Status = outcome.ContractStatus;
        if (outcome.RoomStatus is { } roomStatus) room.Status = roomStatus;
        return previous;
    }
}
