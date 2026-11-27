namespace HomeTour.Domain.Rules;

/// <summary>Pure date-range helpers (inclusive by day).</summary>
public static class DateRangeRules
{
    /// <summary>
    /// Two ranges overlap when aStart &lt;= bEnd AND bStart &lt;= aEnd. A null end date is open-ended.
    /// </summary>
    public static bool Overlaps(DateOnly aStart, DateOnly? aEnd, DateOnly bStart, DateOnly? bEnd)
    {
        var aStartsBeforeBEnds = bEnd is null || aStart <= bEnd.Value;
        var bStartsBeforeAEnds = aEnd is null || bStart <= aEnd.Value;
        return aStartsBeforeBEnds && bStartsBeforeAEnds;
    }
}
