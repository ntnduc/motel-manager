using HomeTour.Application.Contracts;

namespace HomeTour.Application.ContractServices;

public interface IContractServiceItemService
{
    Task<IReadOnlyList<ContractServiceDto>> ListByContractAsync(Guid contractId, bool enabledOnly, CancellationToken ct = default);
    Task<ContractServiceDto> UpdateAsync(UpdateContractServiceRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    Task<ContractServiceDto> ToggleAsync(Guid id, ToggleContractServiceRequest request, CancellationToken ct = default);
    Task<ContractServiceDto> UpdatePriceAsync(Guid id, UpdateContractServicePriceRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<ContractServiceDto>> CloneFromPropertyAsync(Guid contractId, Guid propertyId, CancellationToken ct = default);
}
