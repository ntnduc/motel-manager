using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Properties;

public class PropertyServiceManager(IAppDbContext db, ICurrentUser currentUser) : IPropertyServiceManager
{
    public async Task CreateOrUpdateAsync(IReadOnlyCollection<PropertyServiceItem> items, Guid propertyId,
        IReadOnlyCollection<Guid>? removeIds, CancellationToken ct = default)
    {
        var me = currentUser.UserId;
        var existing = await db.PropertyServices.Where(x => x.PropertyId == propertyId).ToListAsync(ct);

        if (removeIds is { Count: > 0 })
        {
            var toRemove = existing.Where(x => removeIds.Contains(x.Id)).ToList();
            db.PropertyServices.RemoveRange(toRemove);
            foreach (var r in toRemove) existing.Remove(r);
        }

        foreach (var item in items)
        {
            if (item.Id.HasValue && !item.IsNew)
            {
                var row = existing.FirstOrDefault(x => x.Id == item.Id.Value)
                    ?? throw new NotFoundException();
                Apply(row, item);
            }
            else if (item.ServiceId.HasValue)
            {
                // Only system or own services may be mapped.
                var serviceId = item.ServiceId.Value;
                var allowed = await db.Services.AnyAsync(
                    s => s.Id == serviceId && (s.OwnerId == null || s.OwnerId == me), ct);
                if (!allowed) throw new NotFoundException();

                var row = existing.FirstOrDefault(x => x.ServiceId == serviceId);
                if (row is null)
                {
                    row = new PropertyService { PropertyId = propertyId, ServiceId = serviceId };
                    db.PropertyServices.Add(row);
                    existing.Add(row);
                }
                Apply(row, item);
            }
            else
            {
                var service = new Service
                {
                    Name = item.Name,
                    NameSlug = Slug.From(item.Name),
                    CalculationMethod = item.CalculationMethod,
                    Price = item.Price,
                    OwnerId = me,
                    IsDefaultSelected = false,
                    IsActive = true,
                };
                db.Services.Add(service);
                var row = new PropertyService { PropertyId = propertyId, Service = service };
                Apply(row, item);
                db.PropertyServices.Add(row);
                existing.Add(row);
            }
        }
    }

    private static void Apply(PropertyService row, PropertyServiceItem item)
    {
        row.Name = item.Name;
        row.Price = item.Price;
        row.CalculationMethod = item.CalculationMethod;
    }
}
