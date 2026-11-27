using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Common.Paging;

/// <summary>
/// Whitelist of filters: key (case-insensitive) -> how to apply the raw string value.
/// Only keys declared here are ever applied; values are never concatenated into queries.
/// Example: ["status"] = (q, v) => FilterParse.Enum&lt;ContractStatus&gt;(v, out var s) ? q.Where(x => x.Status == s) : q
/// </summary>
public sealed class FilterMap<T> : Dictionary<string, Func<IQueryable<T>, string, IQueryable<T>>>
{
    public FilterMap() : base(StringComparer.OrdinalIgnoreCase) { }
}

/// <summary>
/// Whitelist of sort keys. The indexer takes Expression&lt;Func&lt;T, object&gt;&gt; for concise declaration;
/// the Convert-to-object node the compiler adds for value types is stripped and the real key type
/// is used to build OrderBy/ThenBy, so EF Core translates a plain ORDER BY (no boxing).
/// </summary>
public sealed class SortMap<T> : Dictionary<string, LambdaExpression>
{
    public SortMap() : base(StringComparer.OrdinalIgnoreCase) { }

    public new Expression<Func<T, object>> this[string key]
    {
        set => base[key] = Unwrap(value);
    }

    private static LambdaExpression Unwrap(Expression<Func<T, object>> e)
    {
        var body = e.Body;
        while (body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } u
               && u.Type == typeof(object))
            body = u.Operand;
        return Expression.Lambda(body, e.Parameters);
    }
}

/// <summary>Lenient value parsers for filters: on failure the filter is skipped (not an error).</summary>
public static class FilterParse
{
    public static bool Enum<TEnum>(string v, out TEnum value) where TEnum : struct, Enum
    {
        // IsDefined guards against numeric strings that are not valid members.
        if (System.Enum.TryParse(v, true, out value) && System.Enum.IsDefined(typeof(TEnum), value)) return true;
        value = default;
        return false;
    }

    public static bool Guid(string v, out Guid value) => System.Guid.TryParse(v, out value);
}

public static class QueryableExtensions
{
    /// <summary>
    /// Applies whitelisted filters, optional global search, then sorting. Unknown filter/sort keys are ignored.
    /// If no valid sort key is requested, <paramref name="defaultSort"/> is used.
    /// </summary>
    public static IQueryable<T> ApplyQuery<T>(
        this IQueryable<T> source,
        PagedQuery query,
        FilterMap<T>? filterMap,
        SortMap<T>? sortMap,
        Func<IQueryable<T>, IOrderedQueryable<T>> defaultSort,
        Func<IQueryable<T>, string, IQueryable<T>>? globalSearch = null)
    {
        if (filterMap is not null)
            foreach (var (key, value) in query.Filters)
                if (filterMap.TryGetValue(key, out var apply))
                    source = apply(source, value);

        if (globalSearch is not null && !string.IsNullOrWhiteSpace(query.GlobalKey))
            source = globalSearch(source, query.GlobalKey.Trim());

        IOrderedQueryable<T>? ordered = null;
        if (sortMap is not null)
            foreach (var (field, desc) in query.Sort)
            {
                if (!sortMap.TryGetValue(field, out var key)) continue;
                var method = ordered is null
                    ? (desc ? "OrderByDescending" : "OrderBy")
                    : (desc ? "ThenByDescending" : "ThenBy");
                var src = ordered ?? source;
                var call = Expression.Call(typeof(Queryable), method, new[] { typeof(T), key.ReturnType },
                    src.Expression, Expression.Quote(key));
                ordered = (IOrderedQueryable<T>)src.Provider.CreateQuery<T>(call);
            }

        return ordered ?? defaultSort(source);
    }

    /// <summary>Filter + sort, then count and Skip/Take. Returns { items, total, limit, offset }.</summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> source,
        PagedQuery query,
        FilterMap<T>? filterMap,
        SortMap<T>? sortMap,
        Func<IQueryable<T>, IOrderedQueryable<T>> defaultSort,
        Func<IQueryable<T>, string, IQueryable<T>>? globalSearch = null,
        CancellationToken ct = default)
    {
        var filtered = source.ApplyQuery(query, filterMap, sortMap, defaultSort, globalSearch);
        var total = await filtered.CountAsync(ct);
        var items = await filtered.Skip(query.Offset).Take(query.Limit).ToListAsync(ct);
        return new PagedResult<T>(items, total, query.Limit, query.Offset);
    }
}
