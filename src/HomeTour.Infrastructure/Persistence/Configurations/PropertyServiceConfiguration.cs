using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeTour.Infrastructure.Persistence.Configurations;

public class PropertyServiceConfiguration : IEntityTypeConfiguration<PropertyService>
{
    public void Configure(EntityTypeBuilder<PropertyService> b)
    {
        b.Property(x => x.CalculationMethod).HasConversion<string>();
        b.HasIndex(x => new { x.PropertyId, x.ServiceId }).IsUnique();
        b.HasOne(x => x.Property).WithMany(p => p.PropertyServices).HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Service).WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
    }
}
