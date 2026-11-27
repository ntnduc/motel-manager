namespace HomeTour.Application.Common.Paging;

public readonly record struct SortField(string Field, bool Desc);

/// <summary>
/// Paging/filter/sort request. Limit is clamped to 1..100 (default 20), Offset to >= 0.
/// Filter keys are case-insensitive; sort keeps query-string order.
/// </summary>
public sealed class PagedQuery
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;

    private int _limit = DefaultLimit;
    private int _offset;

    public int Limit { get => _limit; set => _limit = Math.Clamp(value, 1, MaxLimit); }

    public int Offset { get => _offset; set => _offset = Math.Max(0, value); }

    public string? GlobalKey { get; set; }

    public Dictionary<string, string> Filters { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<SortField> Sort { get; } = new();
}
