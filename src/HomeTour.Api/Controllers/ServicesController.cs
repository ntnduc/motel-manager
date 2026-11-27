using HomeTour.Application.Common.Paging;
using HomeTour.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/services")]
public class ServicesController(IServiceCatalogService catalog) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<ServiceDto>> List(PagedQuery query, CancellationToken ct) =>
        catalog.ListAsync(query, ct);

    [HttpGet("default-selected")]
    public Task<IReadOnlyList<ServiceDto>> DefaultSelected(CancellationToken ct) =>
        catalog.GetDefaultSelectedAsync(ct);
}
