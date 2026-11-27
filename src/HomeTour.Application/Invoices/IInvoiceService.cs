namespace HomeTour.Application.Invoices;

public interface IInvoiceService
{
    Task<InvoiceDraftDto> GetDraftForContractAsync(Guid contractId, CancellationToken ct = default);
}
