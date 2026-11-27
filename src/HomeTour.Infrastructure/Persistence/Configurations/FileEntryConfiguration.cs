using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeTour.Infrastructure.Persistence.Configurations;

public class FileEntryConfiguration : IEntityTypeConfiguration<FileEntry>
{
    public void Configure(EntityTypeBuilder<FileEntry> b)
    {
        // Soft-delete filter only; ownership filters come in P1-06.
        b.HasQueryFilter(x => !x.IsDeleted);
        b.HasOne(x => x.Collection).WithMany(c => c.Entries).HasForeignKey(x => x.CollectionId).OnDelete(DeleteBehavior.Cascade);
    }
}
