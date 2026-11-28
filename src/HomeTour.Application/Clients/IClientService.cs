using HomeTour.Application.Common;
using HomeTour.Application.Common.Paging;

namespace HomeTour.Application.Clients;

public interface IClientService
{
    Task<PagedResult<ClientDto>> ListAsync(PagedQuery query, CancellationToken ct = default);
    Task<ClientDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<ClientDto> CreateAsync(ClientRequest request, CancellationToken ct = default);
    Task<ClientDto> UpdateAsync(ClientRequest request, CancellationToken ct = default);

    /// <summary>
    /// Blocked while the client is in an ACTIVE/PENDING_START/WAITING_PAYMENT_INVOICE contract. A client that only
    /// appears in other contracts is kept for history and deactivated instead of removed.
    /// </summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Active clients: label = full name, value = id, extra = { phoneNumber, idCardNumber }.</summary>
    Task<IReadOnlyList<ComboItem>> ComboAsync(CancellationToken ct = default);
}
