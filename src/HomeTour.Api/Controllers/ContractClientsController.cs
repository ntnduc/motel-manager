using HomeTour.Application.ContractClients;
using HomeTour.Application.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/contract-clients")]
public class ContractClientsController(IContractClientService clients) : ControllerBase
{
    [HttpPost]
    public Task<ContractClientDto> Add(AddContractClientRequest request, CancellationToken ct) =>
        clients.AddAsync(request, ct);

    [HttpGet("contract/{contractId:guid}")]
    public Task<IReadOnlyList<ContractClientDto>> List(Guid contractId, [FromQuery] bool activeOnly, CancellationToken ct) =>
        clients.ListByContractAsync(contractId, activeOnly, ct);

    [HttpPut]
    public Task<ContractClientDto> Update(UpdateContractClientRequest request, CancellationToken ct) =>
        clients.UpdateAsync(request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await clients.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPatch("{id:guid}/move-out")]
    public Task<ContractClientDto> MoveOut(Guid id, MoveOutContractClientRequest request, CancellationToken ct) =>
        clients.MoveOutAsync(id, request, ct);

    [HttpPatch("{id:guid}/move-in")]
    public Task<ContractClientDto> MoveIn(Guid id, MoveInContractClientRequest request, CancellationToken ct) =>
        clients.MoveInAsync(id, request, ct);
}
