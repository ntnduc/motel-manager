using HomeTour.Application.ContractServices;
using HomeTour.Application.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/contract-services")]
public class ContractServicesController(IContractServiceItemService services) : ControllerBase
{
    [HttpGet("contract/{contractId:guid}")]
    public Task<IReadOnlyList<ContractServiceDto>> List(Guid contractId, [FromQuery] bool enabledOnly, CancellationToken ct) =>
        services.ListByContractAsync(contractId, enabledOnly, ct);

    [HttpPut]
    public Task<ContractServiceDto> Update(UpdateContractServiceRequest request, CancellationToken ct) =>
        services.UpdateAsync(request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await services.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPatch("{id:guid}/toggle")]
    public Task<ContractServiceDto> Toggle(Guid id, ToggleContractServiceRequest request, CancellationToken ct) =>
        services.ToggleAsync(id, request, ct);

    [HttpPatch("{id:guid}/price")]
    public Task<ContractServiceDto> UpdatePrice(Guid id, UpdateContractServicePriceRequest request, CancellationToken ct) =>
        services.UpdatePriceAsync(id, request, ct);

    [HttpPost("contract/{contractId:guid}/clone-from-property/{propertyId:guid}")]
    public Task<IReadOnlyList<ContractServiceDto>> CloneFromProperty(Guid contractId, Guid propertyId, CancellationToken ct) =>
        services.CloneFromPropertyAsync(contractId, propertyId, ct);
}
