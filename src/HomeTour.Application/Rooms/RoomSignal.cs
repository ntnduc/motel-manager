using HomeTour.Domain.Rules;

namespace HomeTour.Application.Rooms;

/// <summary>Builds the action-engine signal (spec 8.1) for a set of rooms in a fixed number of queries.</summary>
public interface IRoomSignalQuery
{
    /// <summary>Signals keyed by room id; rooms outside the current user's scope are absent.</summary>
    Task<IReadOnlyDictionary<Guid, RoomSignal>> GetAsync(
        IReadOnlyCollection<Guid> roomIds, DateOnly today, CancellationToken ct = default);
}
