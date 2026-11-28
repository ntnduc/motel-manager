using HomeTour.Application.Common;
using HomeTour.Application.Locations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[AllowAnonymous]
[ApiController]
[Route("api/location")]
public class LocationController(ILocationService locations) : ControllerBase
{
    [HttpGet("provinces")]
    public Task<IReadOnlyList<ComboItem>> Provinces(CancellationToken ct) => locations.ProvincesAsync(ct);

    [HttpGet("districts/{provinceCode}")]
    public Task<IReadOnlyList<ComboItem>> Districts(string provinceCode, CancellationToken ct) =>
        locations.DistrictsAsync(provinceCode, ct);

    [HttpGet("wards/{districtCode}")]
    public Task<IReadOnlyList<ComboItem>> Wards(string districtCode, CancellationToken ct) =>
        locations.WardsAsync(districtCode, ct);
}
