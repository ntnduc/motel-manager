using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Infrastructure.Security;

public class PropertyAccessGuard(AppDbContext db, ICurrentUser currentUser) : IPropertyAccessGuard
{
    public async Task EnsurePropertyAccessAsync(Guid propertyId, CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException();

        // Bypass the ownership filter so we can tell "missing" (404) apart from "foreign" (403).
        var ownerId = await db.Properties.IgnoreQueryFilters()
            .Where(p => p.Id == propertyId)
            .Select(p => (Guid?)p.OwnerId)
            .FirstOrDefaultAsync(ct);

        if (ownerId is null) throw new NotFoundException();
        if (ownerId != userId) throw new ForbiddenException();
    }
}
