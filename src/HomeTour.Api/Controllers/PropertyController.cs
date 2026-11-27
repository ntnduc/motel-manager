using HomeTour.Application.Common;
using HomeTour.Application.Common.Paging;
using HomeTour.Application.Properties;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/property")]
public class PropertyController(IPropertyService properties) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<PropertyDto>> List(PagedQuery query, CancellationToken ct) =>
        properties.ListAsync(query, ct);

    [HttpGet("combo")]
    public Task<IReadOnlyList<ComboItem>> Combo(CancellationToken ct) => properties.ComboAsync(ct);

    [HttpGet("{id:guid}")]
    public Task<PropertyDetailDto> Get(Guid id, CancellationToken ct) => properties.GetAsync(id, ct);

    [HttpPost]
    public Task<PropertyDetailDto> Create(PropertyRequest request, CancellationToken ct) =>
        properties.CreateAsync(request, ct);

    [HttpPut]
    public Task<PropertyDetailDto> Update(PropertyRequest request, CancellationToken ct) =>
        properties.UpdateAsync(request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await properties.DeleteAsync(id, ct);
        return Ok(null);
    }
}
