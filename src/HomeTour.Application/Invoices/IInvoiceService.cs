namespace HomeTour.Application.Invoices;

public interface IInvoiceService
{
    Task<InvoiceDraftDto> GetDraftForContractAsync(Guid contractId, CancellationToken ct = default);
    Task<InvoiceCreatedDto> CreateAsync(CreateInvoiceRequest request, CancellationToken ct = default);
}
