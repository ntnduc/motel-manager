using HomeTour.Application.Common.Paging;
using HomeTour.Application.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/contract")]
public class ContractController(IContractService contracts) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<ContractListItemDto>> List(PagedQuery query, CancellationToken ct) =>
        contracts.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<ContractDetailDto> Get(Guid id, CancellationToken ct) => contracts.GetAsync(id, ct);

    [HttpGet("room/{roomId:guid}")]
    public Task<IReadOnlyList<ContractListItemDto>> GetByRoom(Guid roomId, CancellationToken ct) =>
        contracts.GetByRoomAsync(roomId, ct);

    [HttpGet("{id:guid}/history")]
    public Task<IReadOnlyList<ContractChangeLogDto>> History(Guid id, CancellationToken ct) =>
        contracts.GetHistoryAsync(id, ct);

    [HttpPut]
    public Task<ContractDetailDto> Update(UpdateContractRequest request, CancellationToken ct) =>
        contracts.UpdateAsync(request, ct);

    [HttpPost]
    public Task<ContractDetailDto> Create(CreateContractRequest request, CancellationToken ct) =>
        contracts.CreateAsync(request, ct);

    [HttpPost("{id:guid}/activate")]
    public Task<ContractDetailDto> Activate(Guid id, ActivateContractRequest request, CancellationToken ct) =>
        contracts.ActivateAsync(id, request, ct);

    [HttpPost("{id:guid}/confirm-payment")]
    public Task<ContractDetailDto> ConfirmPayment(Guid id, ConfirmContractPaymentRequest request, CancellationToken ct) =>
        contracts.ConfirmPaymentAsync(id, request, ct);

    [HttpPost("{id:guid}/cancel-pre-invoice")]
    public Task<ContractDetailDto> CancelPreInvoice(Guid id, CancelPreInvoiceRequest request, CancellationToken ct) =>
        contracts.CancelPreInvoiceAsync(id, request, ct);

    [HttpPost("{id:guid}/deactivate")]
    public Task<ContractDetailDto> Deactivate(Guid id, DeactivateContractRequest request, CancellationToken ct) =>
        contracts.DeactivateAsync(id, request, ct);

    [HttpPost("{id:guid}/renew")]
    public Task<ContractDetailDto> Renew(Guid id, RenewContractRequest request, CancellationToken ct) =>
        contracts.RenewAsync(id, request, ct);
}
