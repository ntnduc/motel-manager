using System.Text.Json;
using HomeTour.Application.Abstractions;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;

namespace HomeTour.Application.Contracts;

public interface IContractChangeLogWriter
{
    /// <summary>
    /// Adds a change log row (plus a "status" detail row when old/new status differ) to the context.
    /// Does NOT call SaveChanges; the caller commits.
    /// </summary>
    ContractChangeLog Write(
        Contract contract,
        ChangeType changeType,
        string reason,
        ChangeActor actor,
        string? metadata = null,
        ContractStatus? oldStatus = null,
        ContractStatus? newStatus = null);
}

public class ContractChangeLogWriter : IContractChangeLogWriter
{
    private readonly IAppDbContext _db;

    public ContractChangeLogWriter(IAppDbContext db) => _db = db;

    public ContractChangeLog Write(
        Contract contract,
        ChangeType changeType,
        string reason,
        ChangeActor actor,
        string? metadata = null,
        ContractStatus? oldStatus = null,
        ContractStatus? newStatus = null)
    {
        var log = new ContractChangeLog
        {
            Id = Guid.NewGuid(),
            ContractId = contract.Id,
            PropertyId = contract.PropertyId,
            ChangeType = changeType,
            ChangeReason = reason,
            Metadata = metadata,
            Actor = actor,
        };
        _db.ContractChangeLogs.Add(log);

        if (oldStatus.HasValue && newStatus.HasValue && oldStatus != newStatus)
        {
            // Values are stored as raw JSON text (jsonb columns).
            _db.ContractChangeDetails.Add(new ContractChangeDetail
            {
                Id = Guid.NewGuid(),
                ChangeLogId = log.Id,
                ContractId = contract.Id,
                PropertyId = contract.PropertyId,
                Field = "status",
                OldValue = JsonSerializer.Serialize(oldStatus.Value.ToString()),
                NewValue = JsonSerializer.Serialize(newStatus.Value.ToString()),
            });
        }

        return log;
    }
}
