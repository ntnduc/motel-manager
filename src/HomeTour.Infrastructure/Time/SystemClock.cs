using HomeTour.Application.Abstractions;

namespace HomeTour.Infrastructure.Time;

public sealed class SystemClock : IClock
{
    private static readonly TimeZoneInfo VnZone = ResolveZone();

    /// <summary>Current instant in UTC (Kind=Utc, required by Npgsql for timestamptz).</summary>
    public DateTime Now => DateTime.UtcNow;

    /// <summary>Current calendar day in the Vietnam timezone.</summary>
    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, VnZone));

    private static TimeZoneInfo ResolveZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"); }
    }
}
