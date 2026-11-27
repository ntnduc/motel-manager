namespace HomeTour.Application.Contracts;

public interface IContractService
{
    /// <summary>Spec 6.1: creates a contract, its tenants, services, pre-invoice and change log in one transaction.</summary>
    Task<ContractDetailDto> CreateAsync(CreateContractRequest request, CancellationToken ct = default);

    /// <summary>Spec 6.4: PENDING_START to ACTIVE, room becomes OCCUPIED.</summary>
    Task<ContractDetailDto> ActivateAsync(Guid id, ActivateContractRequest request, CancellationToken ct = default);

    /// <summary>Spec 6.5: terminates/ends a contract, blocked by unpaid invoices, releases the room.</summary>
    Task<ContractDetailDto> DeactivateAsync(Guid id, DeactivateContractRequest request, CancellationToken ct = default);

    /// <summary>Spec 6.6: creates the follow-up contract the day after the old endDate and ends the old one when debt-free.</summary>
    Task<ContractDetailDto> RenewAsync(Guid id, RenewContractRequest request, CancellationToken ct = default);
}
