using HomeTour.Application.Common.Paging;

namespace HomeTour.Application.Services;

public interface IServiceCatalogService
{
    /// <summary>Active system services plus the current user's custom ones.</summary>
    Task<PagedResult<ServiceDto>> ListAsync(PagedQuery query, CancellationToken ct = default);

    /// <summary>Active system services flagged as selected by default for a new property.</summary>
    Task<IReadOnlyList<ServiceDto>> GetDefaultSelectedAsync(CancellationToken ct = default);
}
