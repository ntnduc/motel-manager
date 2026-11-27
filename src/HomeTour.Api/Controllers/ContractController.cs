using HomeTour.Application.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/contract")]
public class ContractController(IContractService contracts) : ControllerBase
{
    [HttpPost]
    public Task<ContractDetailDto> Create(CreateContractRequest request, CancellationToken ct) =>
        contracts.CreateAsync(request, ct);

    [HttpPost("{id:guid}/activate")]
    public Task<ContractDetailDto> Activate(Guid id, ActivateContractRequest request, CancellationToken ct) =>
        contracts.ActivateAsync(id, request, ct);

    [HttpPost("{id:guid}/deactivate")]
    public Task<ContractDetailDto> Deactivate(Guid id, DeactivateContractRequest request, CancellationToken ct) =>
        contracts.DeactivateAsync(id, request, ct);

    [HttpPost("{id:guid}/renew")]
    public Task<ContractDetailDto> Renew(Guid id, RenewContractRequest request, CancellationToken ct) =>
        contracts.RenewAsync(id, request, ct);
}
