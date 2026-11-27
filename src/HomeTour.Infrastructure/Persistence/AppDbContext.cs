using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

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

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Money: decimal(15,2). Instants: UTC timestamptz. DateOnly maps to date by default.
        configurationBuilder.Properties<decimal>().HavePrecision(15, 2);
        configurationBuilder.Properties<DateTime>().HaveColumnType("timestamptz");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
