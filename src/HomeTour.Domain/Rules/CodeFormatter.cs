using System.Globalization;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Rules;

/// <summary>Pure rules for contract/invoice code generation: reset decision, padding and format substitution.</summary>
public static class CodeFormatter
{
    public const string DefaultDatePattern = "MMyy";

    /// <summary>
    /// True when the counter must restart from zero. MONTHLY: year-month changed; YEARLY: year changed;
    /// WEEKLY: ISO week (or ISO year) changed; NONE: never. A missing last reset date always resets.
    /// </summary>
    public static bool ShouldReset(CodeResetType type, DateOnly? lastResetDate, DateOnly today)
    {
        if (type == CodeResetType.NONE) return false;
        if (lastResetDate is null) return true;
        var last = lastResetDate.Value;
        return type switch
        {
            CodeResetType.MONTHLY => last.Year != today.Year || last.Month != today.Month,
            CodeResetType.YEARLY => last.Year != today.Year,
            CodeResetType.WEEKLY => ISOWeek.GetYear(last.ToDateTime(TimeOnly.MinValue)) != ISOWeek.GetYear(today.ToDateTime(TimeOnly.MinValue))
                || ISOWeek.GetWeekOfYear(last.ToDateTime(TimeOnly.MinValue)) != ISOWeek.GetWeekOfYear(today.ToDateTime(TimeOnly.MinValue)),
            _ => false,
        };
    }

    /// <summary>Counter left-padded with zeros to <paramref name="length"/> (no truncation).</summary>
    public static string PadCounter(long counter, int length) =>
        counter.ToString(CultureInfo.InvariantCulture).PadLeft(Math.Max(length, 0), '0');

    /// <summary>
    /// Replaces {prefix} {date} {counter} {suffix} in the format. An empty format yields the padded counter only.
    /// </summary>
    public static string Format(string? format, string? prefix, string? suffix, string? datePattern,
        DateOnly today, long counter, int length)
    {
        var padded = PadCounter(counter, length);
        if (string.IsNullOrWhiteSpace(format)) return padded;

        var pattern = string.IsNullOrWhiteSpace(datePattern) ? DefaultDatePattern : datePattern;
        var date = today.ToString(pattern, CultureInfo.InvariantCulture);
        return format
            .Replace("{prefix}", prefix ?? string.Empty)
            .Replace("{date}", date)
            .Replace("{counter}", padded)
            .Replace("{suffix}", suffix ?? string.Empty);
    }
}
