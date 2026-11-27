using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeTour.Infrastructure.Persistence.Configurations;

public class FileCollectionConfiguration : IEntityTypeConfiguration<FileCollection>
{
    public void Configure(EntityTypeBuilder<FileCollection> b)
    {
        // Query filter (soft-delete + ownership) is defined in AppDbContext.OnModelCreating.
        b.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
    }
}
