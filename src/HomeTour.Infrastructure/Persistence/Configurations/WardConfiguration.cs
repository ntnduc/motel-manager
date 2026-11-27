using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeTour.Infrastructure.Persistence.Configurations;

public class WardConfiguration : IEntityTypeConfiguration<Ward>
{
    public void Configure(EntityTypeBuilder<Ward> b)
    {
        b.HasKey(x => x.Code);
        b.HasOne(x => x.District).WithMany(d => d.Wards).HasForeignKey(x => x.DistrictCode).OnDelete(DeleteBehavior.Restrict);
    }
}
