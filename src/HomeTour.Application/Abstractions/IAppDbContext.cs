using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Abstractions;

/// <summary>Minimal persistence surface for application services, implemented by AppDbContext.</summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Service> Services { get; }
    DbSet<PropertyService> PropertyServices { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
