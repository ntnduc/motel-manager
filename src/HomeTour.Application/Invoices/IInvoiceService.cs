using HomeTour.Application.Common.Paging;

namespace HomeTour.Application.Invoices;

public interface IInvoiceService
{
    Task<PagedResult<InvoiceListItemDto>> ListAsync(PagedQuery query, CancellationToken ct = default);
    Task<InvoiceDetailDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<InvoiceDraftDto> GetDraftForContractAsync(Guid contractId, CancellationToken ct = default);
    Task<InvoiceCreatedDto> CreateAsync(CreateInvoiceRequest request, CancellationToken ct = default);
    Task<InvoiceCreatedDto> ConfirmAsync(Guid id, CancellationToken ct = default);
    Task<InvoiceCreatedDto> UpdateItemsAsync(UpdateInvoiceItemsRequest request, CancellationToken ct = default);
    Task<InvoiceCreatedDto> CancelAsync(CancelInvoiceRequest request, CancellationToken ct = default);

    /// <summary>
    /// Cancels an already locked invoice inside a caller-owned transaction (used by the contract flow).
    /// Saves changes but never commits. When fromContractFlow is true the first-invoice rule is skipped.
    /// </summary>
    Task<InvoiceCreatedDto> CancelCoreAsync(Domain.Entities.Invoice lockedInvoice, string reason, bool fromContractFlow,
        CancellationToken ct = default);
}
