namespace HomeTour.Application.Jobs;

public interface IStatusSyncService
{
    /// <summary>
    /// Runs rules 1-5 of the daily status job (spec 8.4). ownerId null = all owners; otherwise only that owner's properties.
    /// Saves a JobRun row with the counts.
    /// </summary>
    Task<StatusSyncResult> RunAsync(Guid? ownerId, DateOnly today, CancellationToken ct = default);

    /// <summary>Latest status sync JobRun (by StartedAt desc), or null when the job never ran.</summary>
    Task<JobRunDto?> GetLastRunAsync(CancellationToken ct = default);
}
