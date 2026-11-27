using HomeTour.Application.Common.Paging;

namespace HomeTour.Application.Contracts;

public interface IContractService
{
    /// <summary>Spec 6.1: creates a contract, its tenants, services, pre-invoice and change log in one transaction.</summary>
    Task<ContractDetailDto> CreateAsync(CreateContractRequest request, CancellationToken ct = default);

    /// <summary>Spec 6.4: PENDING_START to ACTIVE, room becomes OCCUPIED.</summary>
    Task<ContractDetailDto> ActivateAsync(Guid id, ActivateContractRequest request, CancellationToken ct = default);

    /// <summary>Spec 6.2: pays the first invoice of a WAITING_PAYMENT_INVOICE contract and moves the contract once it is paid.</summary>
    Task<ContractDetailDto> ConfirmPaymentAsync(Guid id, ConfirmContractPaymentRequest request, CancellationToken ct = default);

    /// <summary>Spec 6.3: cancels the DRAFT pre-invoice of a waiting contract and moves the contract on.</summary>
    Task<ContractDetailDto> CancelPreInvoiceAsync(Guid id, CancelPreInvoiceRequest request, CancellationToken ct = default);

    /// <summary>Spec 6.5: terminates/ends a contract, blocked by unpaid invoices, releases the room.</summary>
    Task<ContractDetailDto> DeactivateAsync(Guid id, DeactivateContractRequest request, CancellationToken ct = default);

    /// <summary>Spec 6.6: creates the follow-up contract the day after the old endDate and ends the old one when debt-free.</summary>
    Task<ContractDetailDto> RenewAsync(Guid id, RenewContractRequest request, CancellationToken ct = default);

    Task<PagedResult<ContractListItemDto>> ListAsync(PagedQuery query, CancellationToken ct = default);

    Task<ContractDetailDto> GetAsync(Guid id, CancellationToken ct = default);

    /// <summary>All contracts of a room, newest first.</summary>
    Task<IReadOnlyList<ContractListItemDto>> GetByRoomAsync(Guid roomId, CancellationToken ct = default);

    /// <summary>Spec 6.7: limited edit (notes/scan before the end, financial terms only before any payment).</summary>
    Task<ContractDetailDto> UpdateAsync(UpdateContractRequest request, CancellationToken ct = default);

    /// <summary>Change logs with their details, newest first.</summary>
    Task<IReadOnlyList<ContractChangeLogDto>> GetHistoryAsync(Guid id, CancellationToken ct = default);
}
