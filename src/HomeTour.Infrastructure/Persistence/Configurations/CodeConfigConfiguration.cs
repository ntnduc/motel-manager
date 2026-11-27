using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeTour.Infrastructure.Persistence.Configurations;

public class CodeConfigConfiguration : IEntityTypeConfiguration<CodeConfig>
{
    public void Configure(EntityTypeBuilder<CodeConfig> b)
    {
        b.Property(x => x.ResetType).HasConversion<string>();
        b.HasOne(x => x.Property).WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
    }
}
