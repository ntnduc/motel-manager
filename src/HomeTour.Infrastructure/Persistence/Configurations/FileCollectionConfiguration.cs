using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeTour.Infrastructure.Persistence.Configurations;

public class FileCollectionConfiguration : IEntityTypeConfiguration<FileCollection>
{
    public void Configure(EntityTypeBuilder<FileCollection> b)
    {
        // Soft-delete filter only; ownership filters come in P1-06.
        b.HasQueryFilter(x => !x.IsDeleted);
        b.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
    }
}
