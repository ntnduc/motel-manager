using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Abstractions;

/// <summary>Minimal persistence surface for application services, implemented by AppDbContext.</summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Service> Services { get; }
    DbSet<PropertyService> PropertyServices { get; }
    DbSet<Property> Properties { get; }
    DbSet<Room> Rooms { get; }
    DbSet<Client> Clients { get; }
    DbSet<ContractClient> ContractClients { get; }
    DbSet<Contract> Contracts { get; }
    DbSet<ContractService> ContractServices { get; }
    DbSet<ContractChangeLog> ContractChangeLogs { get; }
    DbSet<ContractChangeDetail> ContractChangeDetails { get; }
    DbSet<Invoice> Invoices { get; }
    DbSet<InvoiceItem> InvoiceItems { get; }
    DbSet<Payment> Payments { get; }
    DbSet<FileCollection> FileCollections { get; }
    DbSet<FileEntry> FileEntries { get; }
    DbSet<Province> Provinces { get; }
    DbSet<District> Districts { get; }
    DbSet<Ward> Wards { get; }
    DbSet<JobRun> JobRuns { get; }

    /// <summary>
    /// Same as <see cref="LockByIdAsync{T}(Guid, CancellationToken)"/> but can bypass the ownership query filters,
    /// for background jobs that run without a current user.
    /// </summary>
    Task<T?> LockByIdAsync<T>(Guid id, bool ignoreQueryFilters, CancellationToken ct = default) where T : Domain.Common.BaseEntity;

    /// <summary>Detaches every tracked entity (used by jobs to discard a failed unit of work before continuing).</summary>
    void ClearTracked();

    /// <summary>
    /// SELECT ... FOR UPDATE by id (ownership query filters still apply); requires an active transaction.
    /// On non-relational providers it just loads the tracked entity by id. Returns null when not found/visible.
    /// </summary>
    Task<T?> LockByIdAsync<T>(Guid id, CancellationToken ct = default) where T : Domain.Common.BaseEntity;

    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>Starts a unit of work; disposing without commit rolls back. No-op on non-relational providers.</summary>
    Task<IAppTransaction> BeginTransactionAsync(CancellationToken ct = default);
}

public interface IAppTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct = default);
}
