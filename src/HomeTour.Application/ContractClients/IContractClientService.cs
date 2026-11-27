using HomeTour.Application.Contracts;

namespace HomeTour.Application.ContractClients;

public interface IContractClientService
{
    Task<ContractClientDto> AddAsync(AddContractClientRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<ContractClientDto>> ListByContractAsync(Guid contractId, bool activeOnly, CancellationToken ct = default);
    Task<ContractClientDto> UpdateAsync(UpdateContractClientRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    Task<ContractClientDto> MoveOutAsync(Guid id, MoveOutContractClientRequest request, CancellationToken ct = default);
    Task<ContractClientDto> MoveInAsync(Guid id, MoveInContractClientRequest request, CancellationToken ct = default);
}
