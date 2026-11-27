using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeTour.Infrastructure.Persistence.Configurations;

public class ContractClientConfiguration : IEntityTypeConfiguration<ContractClient>
{
    public void Configure(EntityTypeBuilder<ContractClient> b)
    {
        b.HasIndex(x => new { x.ContractId, x.ClientId }).IsUnique();
        b.HasOne(x => x.Contract).WithMany(c => c.Clients).HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Client).WithMany(c => c.ContractClients).HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
    }
}
