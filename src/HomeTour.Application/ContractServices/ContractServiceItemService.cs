using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Contracts;
using Microsoft.EntityFrameworkCore;
using Entity = HomeTour.Domain.Entities.ContractService;

namespace HomeTour.Application.ContractServices;

public class ContractServiceItemService(IAppDbContext db, IPropertyAccessGuard guard) : IContractServiceItemService
{
    public async Task<IReadOnlyList<ContractServiceDto>> ListByContractAsync(Guid contractId, bool enabledOnly, CancellationToken ct = default)
    {
        var contract = await db.Contracts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == contractId, ct)
            ?? throw new NotFoundException("Hợp đồng không tồn tại");
        await guard.EnsurePropertyAccessAsync(contract.PropertyId, ct);
        var query = db.ContractServices.AsNoTracking().Where(x => x.ContractId == contractId);
        if (enabledOnly) query = query.Where(x => x.IsEnabled);
        var list = await query.OrderBy(x => x.Name).ToListAsync(ct);
        return list.Select(ToDto).ToList();
    }

    public async Task<ContractServiceDto> UpdateAsync(UpdateContractServiceRequest request, CancellationToken ct = default)
    {
        var s = await LoadAsync(request.Id, ct);
        s.Name = request.Name.Trim();
        s.Price = request.Price;
        s.CalculationMethod = request.CalculationMethod;
        s.IsEnabled = request.IsEnabled;
        s.HelperValue = request.HelperValue;
        s.Notes = request.Notes;
        await db.SaveChangesAsync(ct);
        return ToDto(s);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var s = await LoadAsync(id, ct);
        db.ContractServices.Remove(s);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ContractServiceDto> ToggleAsync(Guid id, ToggleContractServiceRequest request, CancellationToken ct = default)
    {
        var s = await LoadAsync(id, ct);
        s.IsEnabled = request.IsEnabled;
        await db.SaveChangesAsync(ct);
        return ToDto(s);
    }

    public async Task<ContractServiceDto> UpdatePriceAsync(Guid id, UpdateContractServicePriceRequest request, CancellationToken ct = default)
    {
        var s = await LoadAsync(id, ct);
        s.Price = request.Price;
        await db.SaveChangesAsync(ct);
        return ToDto(s);
    }

    /// <summary>Copies property services whose name is not yet on the contract; copies are enabled.</summary>
    public async Task<IReadOnlyList<ContractServiceDto>> CloneFromPropertyAsync(Guid contractId, Guid propertyId, CancellationToken ct = default)
    {
        var contract = await db.Contracts.FirstOrDefaultAsync(c => c.Id == contractId, ct)
            ?? throw new NotFoundException("Hợp đồng không tồn tại");
        await guard.EnsurePropertyAccessAsync(contract.PropertyId, ct);
        if (propertyId != contract.PropertyId)
            await guard.EnsurePropertyAccessAsync(propertyId, ct);

        var existing = await db.ContractServices.Where(x => x.ContractId == contractId).ToListAsync(ct);
        var names = existing.Select(x => x.Name.Trim().ToLowerInvariant()).ToHashSet();
        var propertyServices = await db.PropertyServices.AsNoTracking()
            .Where(x => x.PropertyId == propertyId).OrderBy(x => x.Name).ToListAsync(ct);

        foreach (var ps in propertyServices)
        {
            if (!names.Add(ps.Name.Trim().ToLowerInvariant())) continue;
            var copy = new Entity
            {
                Id = Guid.NewGuid(),
                ContractId = contractId,
                PropertyId = contract.PropertyId,
                Name = ps.Name,
                Price = ps.Price,
                CalculationMethod = ps.CalculationMethod,
                IsEnabled = true,
            };
            db.ContractServices.Add(copy);
            existing.Add(copy);
        }
        await db.SaveChangesAsync(ct);
        return existing.OrderBy(x => x.Name).Select(ToDto).ToList();
    }

    private async Task<Entity> LoadAsync(Guid id, CancellationToken ct)
    {
        var s = await db.ContractServices.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Dịch vụ hợp đồng không tồn tại");
        await guard.EnsurePropertyAccessAsync(s.PropertyId, ct);
        return s;
    }

    private static ContractServiceDto ToDto(Entity x) =>
        new(x.Id, x.Name, x.Price, x.CalculationMethod, x.IsEnabled, x.HelperValue, x.Notes);
}
