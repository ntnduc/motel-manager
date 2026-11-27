using HomeTour.Application.Common;
using HomeTour.Application.Common.Paging;

namespace HomeTour.Application.Rooms;

public interface IRoomService
{
    Task<PagedResult<RoomDto>> ListAsync(PagedQuery query, CancellationToken ct = default);
    Task<RoomDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<RoomDto> CreateAsync(RoomRequest request, CancellationToken ct = default);
    Task<RoomDto> UpdateAsync(RoomRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    Task<RoomServicesDto> GetServicesAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ComboItem>> ComboContractableAsync(Guid? propertyId, CancellationToken ct = default);
}
