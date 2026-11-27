namespace HomeTour.Application.Contracts;

public interface IContractService
{
    /// <summary>Spec 6.1: creates a contract, its tenants, services, pre-invoice and change log in one transaction.</summary>
    Task<ContractDetailDto> CreateAsync(CreateContractRequest request, CancellationToken ct = default);
}
