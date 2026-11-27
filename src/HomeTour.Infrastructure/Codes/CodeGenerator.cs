using HomeTour.Application.Abstractions;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using HomeTour.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Infrastructure.Codes;

public class CodeGenerator(AppDbContext db, IClock clock) : ICodeGenerator
{
    public async Task<string> NextAsync(string code, Guid propertyId, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null && db.Database.IsRelational())
            throw new InvalidOperationException("Code generation requires the caller's active transaction");

        // Property config wins; otherwise the default config (PropertyId null). No config at all => plain counter.
        var config = await db.CodeConfigs.AsNoTracking()
                         .FirstOrDefaultAsync(c => c.Code == code && c.PropertyId == propertyId, ct)
                     ?? await db.CodeConfigs.AsNoTracking()
                         .FirstOrDefaultAsync(c => c.Code == code && c.PropertyId == null, ct);

        var sequence = await LoadLockedSequenceAsync(code, propertyId, ct);
        if (sequence is null)
        {
            sequence = new CodeSequence { Code = code, PropertyId = propertyId, Counter = 0 };
            db.CodeSequences.Add(sequence);
        }

        var today = clock.Today;
        var resetType = config?.ResetType ?? CodeResetType.NONE;
        if (CodeFormatter.ShouldReset(resetType, sequence.LastResetDate, today))
            sequence.Counter = 0;
        if (resetType != CodeResetType.NONE)
            sequence.LastResetDate = today;

        sequence.Counter++;
        sequence.CurrentValue = CodeFormatter.PadCounter(sequence.Counter, config?.Length ?? 0);

        // Changes are only staged: the caller saves and commits in its own transaction.
        return CodeFormatter.Format(config?.Format, config?.Prefix, config?.Suffix, config?.FormatDatePattern,
            today, sequence.Counter, config?.Length ?? 0);
    }

    private async Task<CodeSequence?> LoadLockedSequenceAsync(string code, Guid propertyId, CancellationToken ct)
    {
        // Probe without tracking, then lock by id so a stale tracked copy cannot hide fresh values.
        var id = await db.CodeSequences.AsNoTracking()
            .Where(s => s.Code == code && s.PropertyId == propertyId)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(ct);
        if (id is null) return null;

        if (!db.Database.IsRelational())
            return await db.CodeSequences.FirstAsync(s => s.Id == id.Value, ct);

        var locked = await db.LockByIdAsync<CodeSequence>(id.Value, ignoreQueryFilters: true, ct);
        if (locked is null) return null;
        await db.Entry(locked).ReloadAsync(ct);
        return locked;
    }
}
