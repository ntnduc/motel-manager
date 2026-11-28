using HomeTour.Application.Abstractions;
using HomeTour.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Locations;

public class LocationService(IAppDbContext db) : ILocationService
{
    public async Task<IReadOnlyList<ComboItem>> ProvincesAsync(CancellationToken ct = default) =>
        await db.Provinces.AsNoTracking().OrderBy(p => p.Code)
            .Select(p => new ComboItem(p.FullName, p.Code, new LocationExtra(p.Name)))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ComboItem>> DistrictsAsync(string provinceCode, CancellationToken ct = default) =>
        await db.Districts.AsNoTracking().Where(d => d.ProvinceCode == provinceCode).OrderBy(d => d.Code)
            .Select(d => new ComboItem(d.FullName, d.Code, new LocationExtra(d.Name)))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ComboItem>> WardsAsync(string districtCode, CancellationToken ct = default) =>
        await db.Wards.AsNoTracking().Where(w => w.DistrictCode == districtCode).OrderBy(w => w.Code)
            .Select(w => new ComboItem(w.FullName, w.Code, new LocationExtra(w.Name)))
            .ToListAsync(ct);
}
