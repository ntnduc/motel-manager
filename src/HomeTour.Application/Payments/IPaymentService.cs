using HomeTour.Application.Common.Paging;

namespace HomeTour.Application.Payments;

public interface IPaymentService
{
    Task<PagedResult<PaymentDto>> ListAsync(PagedQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<PaymentDto>> GetByInvoiceAsync(Guid invoiceId, CancellationToken ct = default);

    /// <summary>Payments are immutable: always throws BusinessException.</summary>
    Task<PaymentDto> UpdateAsync(Guid id, CancellationToken ct = default);

    /// <summary>Payments are immutable: always throws BusinessException.</summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
