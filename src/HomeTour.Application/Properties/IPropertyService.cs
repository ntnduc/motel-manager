using HomeTour.Application.Common;
using HomeTour.Application.Common.Paging;

namespace HomeTour.Application.Properties;

public interface IPropertyService
{
    Task<PagedResult<PropertyDto>> ListAsync(PagedQuery query, CancellationToken ct = default);
    Task<PropertyDetailDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<PropertyDetailDto> CreateAsync(PropertyRequest request, CancellationToken ct = default);
    Task<PropertyDetailDto> UpdateAsync(PropertyRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ComboItem>> ComboAsync(CancellationToken ct = default);
}
