using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Paging;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Services;

public class ServiceCatalogService(IAppDbContext db, ICurrentUser currentUser) : IServiceCatalogService
{
    private static readonly FilterMap<Service> Filters = new()
    {
        ["calculationMethod"] = (q, v) => FilterParse.Enum<ServiceCalculationMethod>(v, out var m)
            ? q.Where(x => x.CalculationMethod == m) : q,
        ["isDefaultSelected"] = (q, v) => bool.TryParse(v, out var b) ? q.Where(x => x.IsDefaultSelected == b) : q,
    };

    private static readonly SortMap<Service> Sorts = new()
    {
        ["name"] = x => x.Name,
        ["price"] = x => x.Price,
    };

    public async Task<PagedResult<ServiceDto>> ListAsync(PagedQuery query, CancellationToken ct = default)
    {
        var result = await Visible().ToPagedResultAsync(
            query, Filters, Sorts,
            q => q.OrderBy(x => x.OwnerId != null).ThenBy(x => x.Name),
            // Accent-insensitive: compare against the stored slug.
            (q, key) =>
            {
                var slug = Slug.From(key);
                return slug.Length == 0 ? q : q.Where(x => x.NameSlug.Contains(slug));
            }, ct);

        return new PagedResult<ServiceDto>(result.Items.Select(ToDto).ToList(), result.Total, result.Limit, result.Offset);
    }

    public async Task<IReadOnlyList<ServiceDto>> GetDefaultSelectedAsync(CancellationToken ct = default)
    {
        var items = await Visible()
            .Where(x => x.OwnerId == null && x.IsDefaultSelected)
            .OrderBy(x => x.Name)
            .ToListAsync(ct);
        return items.Select(ToDto).ToList();
    }

    private IQueryable<Service> Visible()
    {
        var me = currentUser.UserId;
        return db.Services.AsNoTracking()
            .Where(x => x.IsActive && (x.OwnerId == null || x.OwnerId == me));
    }

    private static ServiceDto ToDto(Service s) => new(
        s.Id, s.Name, s.CalculationMethod, s.Icon, s.DefaultUnitName, s.IsDefaultSelected, s.Price, s.OwnerId);
}
