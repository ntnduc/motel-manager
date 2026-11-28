using HomeTour.Application.Common;

namespace HomeTour.Application.Locations;

/// <summary>VN administrative units as combos: label = full name, value = code, extra = { name }.</summary>
public interface ILocationService
{
    Task<IReadOnlyList<ComboItem>> ProvincesAsync(CancellationToken ct = default);

    /// <summary>Empty when the province code is unknown.</summary>
    Task<IReadOnlyList<ComboItem>> DistrictsAsync(string provinceCode, CancellationToken ct = default);

    /// <summary>Empty when the district code is unknown.</summary>
    Task<IReadOnlyList<ComboItem>> WardsAsync(string districtCode, CancellationToken ct = default);
}

public record LocationExtra(string Name);
