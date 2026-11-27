using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeTour.Infrastructure.Persistence.Configurations;

public class ContractServiceConfiguration : IEntityTypeConfiguration<ContractService>
{
    public void Configure(EntityTypeBuilder<ContractService> b)
    {
        b.Property(x => x.CalculationMethod).HasConversion<string>();
        b.HasOne(x => x.Contract).WithMany(c => c.Services).HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
    }
}
