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
}
