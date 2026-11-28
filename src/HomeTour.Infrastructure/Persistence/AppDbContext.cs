using HomeTour.Application.Abstractions;
using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Infrastructure.Persistence;

public class AppDbContext : DbContext, IAppDbContext
{
    private readonly ICurrentUser? _currentUser;

    public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser? currentUser = null) : base(options)
    {
        _currentUser = currentUser;
    }

    // Instance member: EF parameterizes it per context instance in query filters. Null => nothing matches.
    private Guid? CurrentUserId => _currentUser?.UserId;

    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Property> Properties => Set<Property>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<PropertyService> PropertyServices => Set<PropertyService>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Contract> Contracts => Set<Contract>();
    public DbSet<ContractClient> ContractClients => Set<ContractClient>();
    public DbSet<ContractService> ContractServices => Set<ContractService>();
    public DbSet<ContractChangeLog> ContractChangeLogs => Set<ContractChangeLog>();
    public DbSet<ContractChangeDetail> ContractChangeDetails => Set<ContractChangeDetail>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<CodeConfig> CodeConfigs => Set<CodeConfig>();
    public DbSet<CodeSequence> CodeSequences => Set<CodeSequence>();
    public DbSet<FileCollection> FileCollections => Set<FileCollection>();
    public DbSet<FileEntry> FileEntries => Set<FileEntry>();
    public DbSet<Province> Provinces => Set<Province>();
    public DbSet<District> Districts => Set<District>();
    public DbSet<Ward> Wards => Set<Ward>();
    public DbSet<JobRun> JobRuns => Set<JobRun>();

    public Task<T?> LockByIdAsync<T>(Guid id, CancellationToken ct = default) where T : Domain.Common.BaseEntity
        => LockByIdAsync<T>(id, false, ct);

    public void ClearTracked() => ChangeTracker.Clear();

    public async Task<T?> LockByIdAsync<T>(Guid id, bool ignoreQueryFilters, CancellationToken ct = default) where T : Domain.Common.BaseEntity
    {
        if (!Database.IsRelational())
        {
            IQueryable<T> q = Set<T>();
            if (ignoreQueryFilters) q = q.IgnoreQueryFilters();
            return await q.FirstOrDefaultAsync(x => x.Id == id, ct);
        }
        var locked = await LockExtensions.LockByIdAsync<T>(this, id, ignoreQueryFilters, ct);
        // Refresh in case a stale tracked copy was returned.
        if (locked is not null) await Entry(locked).ReloadAsync(ct);
        return locked;
    }

    public async Task<IAppTransaction> BeginTransactionAsync(CancellationToken ct = default)
    {
        // InMemory (tests) has no transactions: fall back to a no-op scope.
        if (!Database.IsRelational()) return new NoopTransaction();
        return new EfTransaction(await Database.BeginTransactionAsync(ct));
    }

    private sealed class NoopTransaction : IAppTransaction
    {
        public Task CommitAsync(CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class EfTransaction(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction inner) : IAppTransaction
    {
        public Task CommitAsync(CancellationToken ct = default) => inner.CommitAsync(ct);
        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Money: decimal(15,2). Instants: UTC timestamptz. DateOnly maps to date by default.
        configurationBuilder.Properties<decimal>().HavePrecision(15, 2);
        configurationBuilder.Properties<DateTime>().HaveColumnType("timestamptz");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // All ownership filters live here: EF Core 8 allows only one HasQueryFilter per entity (last call wins).
        // IgnoreQueryFilters() also drops soft-delete filters (FileCollection/FileEntry): callers must re-apply !IsDeleted.
        modelBuilder.Entity<Property>().HasQueryFilter(e => e.OwnerId == CurrentUserId);
        modelBuilder.Entity<Client>().HasQueryFilter(e => e.OwnerId == CurrentUserId);
        modelBuilder.Entity<FileCollection>().HasQueryFilter(e => !e.IsDeleted && e.OwnerId == CurrentUserId);
        // Public files are read anonymously through IgnoreQueryFilters() in FileService.
        modelBuilder.Entity<FileEntry>().HasQueryFilter(e => !e.IsDeleted && e.OwnerId == CurrentUserId);

        modelBuilder.Entity<Room>().HasQueryFilter(e => Set<Property>().Any(p => p.Id == e.PropertyId && p.OwnerId == CurrentUserId));
        modelBuilder.Entity<Contract>().HasQueryFilter(e => Set<Property>().Any(p => p.Id == e.PropertyId && p.OwnerId == CurrentUserId));
        modelBuilder.Entity<ContractClient>().HasQueryFilter(e => Set<Property>().Any(p => p.Id == e.PropertyId && p.OwnerId == CurrentUserId));
        modelBuilder.Entity<ContractService>().HasQueryFilter(e => Set<Property>().Any(p => p.Id == e.PropertyId && p.OwnerId == CurrentUserId));
        modelBuilder.Entity<Invoice>().HasQueryFilter(e => Set<Property>().Any(p => p.Id == e.PropertyId && p.OwnerId == CurrentUserId));
        modelBuilder.Entity<InvoiceItem>().HasQueryFilter(e => Set<Property>().Any(p => p.Id == e.PropertyId && p.OwnerId == CurrentUserId));
        modelBuilder.Entity<Payment>().HasQueryFilter(e => Set<Property>().Any(p => p.Id == e.PropertyId && p.OwnerId == CurrentUserId));
    }
}
