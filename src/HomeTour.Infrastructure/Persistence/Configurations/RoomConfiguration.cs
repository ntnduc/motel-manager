using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeTour.Infrastructure.Persistence.Configurations;

public class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> b)
    {
        b.Property(x => x.Status).HasConversion<string>();
        b.HasIndex(x => x.PropertyId);
        b.HasOne(x => x.Property).WithMany(p => p.Rooms).HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ImageCollection).WithMany().HasForeignKey(x => x.ImageCollectionId).OnDelete(DeleteBehavior.SetNull);
    }
}
