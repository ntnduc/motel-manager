namespace HomeTour.Application.Jobs;

public interface IStatusSyncService
{
    /// <summary>
    /// Runs rules 1-5 of the daily status job (spec 8.4). ownerId null = all owners; otherwise only that owner's properties.
    /// Saves a JobRun row with the counts.
    /// </summary>
    Task<StatusSyncResult> RunAsync(Guid? ownerId, DateOnly today, CancellationToken ct = default);

    /// <summary>
    /// Rule 5 for one contract, used right after a payment (spec 8.4): an EXPIRED contract with no unpaid invoice left
    /// becomes ENDED and its room is released. Runs inside the caller's transaction (never begins or commits one).
    /// Returns false when nothing changed.
    /// </summary>
    Task<bool> SettleExpiredContractAsync(Guid contractId, CancellationToken ct = default);

    /// <summary>Latest status sync JobRun (by StartedAt desc), or null when the job never ran.</summary>
    Task<JobRunDto?> GetLastRunAsync(CancellationToken ct = default);
}
