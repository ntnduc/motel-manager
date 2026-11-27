namespace HomeTour.Domain.Rules;

/// <summary>Pure lockout rule: 5 consecutive failed logins lock the account for 5 minutes.</summary>
public static class LoginLockout
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(5);

    /// <summary>True while the lockout end lies in the future.</summary>
    public static bool IsLocked(DateTime? lockoutEndAt, DateTime now) =>
        lockoutEndAt.HasValue && lockoutEndAt.Value > now;

    /// <summary>
    /// Returns the new counter state after a failed attempt. An expired lockout is cleared first,
    /// so the counter restarts from zero; reaching the limit sets the lockout end and resets the counter.
    /// </summary>
    public static (int FailedCount, DateTime? LockoutEndAt) RegisterFailure(
        int failedCount, DateTime? lockoutEndAt, DateTime now)
    {
        if (lockoutEndAt.HasValue && lockoutEndAt.Value <= now)
        {
            failedCount = 0;
            lockoutEndAt = null;
        }

        failedCount++;
        if (failedCount >= MaxFailedAttempts)
            return (0, now + LockDuration);

        return (failedCount, lockoutEndAt);
    }
}
