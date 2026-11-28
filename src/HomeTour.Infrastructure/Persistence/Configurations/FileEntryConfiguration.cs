using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeTour.Infrastructure.Persistence.Configurations;

public class FileEntryConfiguration : IEntityTypeConfiguration<FileEntry>
{
    public void Configure(EntityTypeBuilder<FileEntry> b)
    {
        // Query filter (soft-delete + ownership) is defined in AppDbContext.OnModelCreating.
        b.HasOne(x => x.Collection).WithMany(c => c.Entries).HasForeignKey(x => x.CollectionId).OnDelete(DeleteBehavior.Cascade);
    }
}
