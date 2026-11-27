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
    DbSet<Province> Provinces { get; }
    DbSet<District> Districts { get; }
    DbSet<Ward> Wards { get; }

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
