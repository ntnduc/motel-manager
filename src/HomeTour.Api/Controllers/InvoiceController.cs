using HomeTour.Application.Common.Paging;
using HomeTour.Application.Invoices;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/invoice")]
public class InvoiceController(IInvoiceService invoices, IInvoicePaymentService payments) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<InvoiceListItemDto>> List(PagedQuery query, CancellationToken ct) =>
        invoices.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<InvoiceDetailDto> Get(Guid id, CancellationToken ct) => invoices.GetAsync(id, ct);

    [HttpPatch("payment")]
    public Task<InvoiceCreatedDto> RecordPayment([FromBody] RecordPaymentRequest request, CancellationToken ct) =>
        payments.RecordPaymentAsync(request, ct);

    [HttpPost]
    public Task<InvoiceCreatedDto> Create([FromBody] CreateInvoiceRequest request, CancellationToken ct) =>
        invoices.CreateAsync(request, ct);

    [HttpPatch("confirm/{id:guid}")]
    public Task<InvoiceCreatedDto> Confirm(Guid id, CancellationToken ct) => invoices.ConfirmAsync(id, ct);

    [HttpPatch("cancel")]
    public Task<InvoiceCreatedDto> Cancel([FromBody] CancelInvoiceRequest request, CancellationToken ct) =>
        invoices.CancelAsync(request, ct);

    [HttpPatch("items")]
    public Task<InvoiceCreatedDto> UpdateItems([FromBody] UpdateInvoiceItemsRequest request, CancellationToken ct) =>
        invoices.UpdateItemsAsync(request, ct);

    [HttpGet("draft-for-contract/{contractId:guid}")]
    public Task<InvoiceDraftDto> GetDraftForContract(Guid contractId, CancellationToken ct) =>
        invoices.GetDraftForContractAsync(contractId, ct);
}
