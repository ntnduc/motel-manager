using HomeTour.Application.Common;
using HomeTour.Application.Common.Paging;
using HomeTour.Application.Rooms;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/rooms")]
public class RoomsController(IRoomService rooms) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<RoomDto>> List(PagedQuery query, CancellationToken ct) => rooms.ListAsync(query, ct);

    [HttpGet("combo-contractable")]
    public Task<IReadOnlyList<ComboItem>> ComboContractable([FromQuery] Guid? propertyId, CancellationToken ct) =>
        rooms.ComboContractableAsync(propertyId, ct);

    [HttpGet("{id:guid}")]
    public Task<RoomDto> Get(Guid id, CancellationToken ct) => rooms.GetAsync(id, ct);

    [HttpGet("{id:guid}/services")]
    public Task<RoomServicesDto> GetServices(Guid id, CancellationToken ct) => rooms.GetServicesAsync(id, ct);

    [HttpPost]
    public Task<RoomDto> Create(RoomRequest request, CancellationToken ct) => rooms.CreateAsync(request, ct);

    [HttpPut]
    public Task<RoomDto> Update(RoomRequest request, CancellationToken ct) => rooms.UpdateAsync(request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await rooms.DeleteAsync(id, ct);
        return Ok(null);
    }
}
