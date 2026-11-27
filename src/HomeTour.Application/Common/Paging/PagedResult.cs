namespace HomeTour.Application.Common.Paging;

/// <summary>Paged list payload, serialized as { items, total, limit, offset }.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Limit, int Offset);
