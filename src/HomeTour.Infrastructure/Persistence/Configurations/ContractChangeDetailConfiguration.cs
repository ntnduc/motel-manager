using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeTour.Infrastructure.Persistence.Configurations;

public class ContractChangeDetailConfiguration : IEntityTypeConfiguration<ContractChangeDetail>
{
    public void Configure(EntityTypeBuilder<ContractChangeDetail> b)
    {
        b.Property(x => x.OldValue).HasColumnType("jsonb");
        b.Property(x => x.NewValue).HasColumnType("jsonb");
        b.HasOne(x => x.ChangeLog).WithMany(l => l.Details).HasForeignKey(x => x.ChangeLogId).OnDelete(DeleteBehavior.Cascade);
    }
}
