using HomeTour.Application.Clients;
using HomeTour.Application.Common;
using HomeTour.Application.Common.Paging;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/client")]
public class ClientController(IClientService clients) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<ClientDto>> List(PagedQuery query, CancellationToken ct) => clients.ListAsync(query, ct);

    [HttpGet("combo")]
    public Task<IReadOnlyList<ComboItem>> Combo(CancellationToken ct) => clients.ComboAsync(ct);

    [HttpGet("{id:guid}")]
    public Task<ClientDto> Get(Guid id, CancellationToken ct) => clients.GetAsync(id, ct);

    [HttpPost]
    public Task<ClientDto> Create(ClientRequest request, CancellationToken ct) => clients.CreateAsync(request, ct);

    [HttpPut]
    public Task<ClientDto> Update(ClientRequest request, CancellationToken ct) => clients.UpdateAsync(request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await clients.DeleteAsync(id, ct);
        return Ok(null);
    }
}
