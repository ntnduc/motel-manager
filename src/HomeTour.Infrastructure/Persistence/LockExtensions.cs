using HomeTour.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace HomeTour.Infrastructure.Persistence;

public static class LockExtensions
{
    /// <summary>
    /// Loads the row with the given id using SELECT ... FOR UPDATE. Requires an active transaction.
    /// Returns null when the row does not exist or is outside the current query filters (ownership, soft delete).
    /// Pass <paramref name="ignoreQueryFilters"/> = true for background jobs without a user.
    /// </summary>
    public static async Task<T?> LockByIdAsync<T>(this DbContext db, Guid id, bool ignoreQueryFilters = false,
        CancellationToken ct = default) where T : BaseEntity
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Row lock requires an active transaction");

        var entityType = db.Model.FindEntityType(typeof(T))
            ?? throw new InvalidOperationException($"{typeof(T).Name} is not part of the model");
        var table = entityType.GetTableName()
            ?? throw new InvalidOperationException($"{typeof(T).Name} is not mapped to a table");
        var schema = entityType.GetSchema();
        var idColumn = entityType.FindProperty(nameof(BaseEntity.Id))!
            .GetColumnName(StoreObjectIdentifier.Table(table, schema));

        // Only identifiers from model metadata are interpolated; the id is a parameter.
        var quotedTable = schema is null ? Quote(table) : $"{Quote(schema)}.{Quote(table)}";
        var sql = $"SELECT * FROM {quotedTable} WHERE {Quote(idColumn!)} = {{0}} FOR UPDATE";

        IQueryable<T> query = db.Set<T>().FromSqlRaw(sql, id);
        if (ignoreQueryFilters) query = query.IgnoreQueryFilters();
        return await query.FirstOrDefaultAsync(ct);
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";
}
