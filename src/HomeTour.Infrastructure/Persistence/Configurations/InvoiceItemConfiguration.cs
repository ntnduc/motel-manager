using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeTour.Infrastructure.Persistence.Configurations;

public class InvoiceItemConfiguration : IEntityTypeConfiguration<InvoiceItem>
{
    public void Configure(EntityTypeBuilder<InvoiceItem> b)
    {
        b.Property(x => x.Type).HasConversion<string>();
        b.Property(x => x.CalculationMethod).HasConversion<string>();
        b.Property(x => x.Metadata).HasColumnType("jsonb");
        b.HasOne(x => x.Invoice).WithMany(i => i.Items).HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.ContractService).WithMany().HasForeignKey(x => x.ContractServiceId).OnDelete(DeleteBehavior.Restrict);
    }
}
