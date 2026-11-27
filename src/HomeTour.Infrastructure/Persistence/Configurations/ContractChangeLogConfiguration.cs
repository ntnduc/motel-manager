using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeTour.Infrastructure.Persistence.Configurations;

public class ContractChangeLogConfiguration : IEntityTypeConfiguration<ContractChangeLog>
{
    public void Configure(EntityTypeBuilder<ContractChangeLog> b)
    {
        b.Property(x => x.ChangeType).HasConversion<string>();
        b.Property(x => x.Actor).HasConversion<string>();
        b.Property(x => x.Metadata).HasColumnType("jsonb");
        b.HasOne(x => x.Contract).WithMany(c => c.ChangeLogs).HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
    }
}
