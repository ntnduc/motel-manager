using HomeTour.Application.Common.Paging;
using HomeTour.Application.Payments;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/payment")]
public class PaymentController(IPaymentService payments) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<PaymentDto>> List(PagedQuery query, CancellationToken ct) =>
        payments.ListAsync(query, ct);

    [HttpGet("invoice/{invoiceId:guid}")]
    public Task<IReadOnlyList<PaymentDto>> GetByInvoice(Guid invoiceId, CancellationToken ct) =>
        payments.GetByInvoiceAsync(invoiceId, ct);

    // Payments are immutable; both verbs always answer with the business error.
    [HttpPut("{id:guid}")]
    [HttpPatch("{id:guid}")]
    public Task<PaymentDto> Update(Guid id, CancellationToken ct) => payments.UpdateAsync(id, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await payments.DeleteAsync(id, ct);
        return Ok(null);
    }
}
