using HomeTour.Application.Invoices;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/invoice")]
public class InvoiceController(IInvoiceService invoices) : ControllerBase
{
    [HttpGet("draft-for-contract/{contractId:guid}")]
    public Task<InvoiceDraftDto> GetDraftForContract(Guid contractId, CancellationToken ct) =>
        invoices.GetDraftForContractAsync(contractId, ct);
}
