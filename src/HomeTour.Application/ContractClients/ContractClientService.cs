using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Contracts;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.ContractClients;

public class ContractClientService(
    IAppDbContext db,
    IPropertyAccessGuard guard,
    ICurrentUser currentUser,
    IClock clock) : IContractClientService
{
    public async Task<ContractClientDto> AddAsync(AddContractClientRequest request, CancellationToken ct = default)
    {
        var ownerId = currentUser.UserId ?? throw new UnauthorizedException();
        var contract = await db.Contracts.FirstOrDefaultAsync(c => c.Id == request.ContractId, ct)
            ?? throw new NotFoundException("Hợp đồng không tồn tại");
        await guard.EnsurePropertyAccessAsync(contract.PropertyId, ct);

        var phone = PhoneNormalizer.Normalize(request.PhoneNumber)!;
        // Reuse the owner's client by normalized phone, else create one.
        var client = await db.Clients.FirstOrDefaultAsync(c => c.OwnerId == ownerId && c.PhoneNumber == phone, ct);
        if (client is not null &&
            await db.ContractClients.AnyAsync(x => x.ContractId == contract.Id && x.ClientId == client.Id, ct))
            throw new BusinessException("Người này đã được thêm vào hợp đồng");

        if (client is null)
        {
            client = new Client
            {
                Id = Guid.NewGuid(),
                OwnerId = ownerId,
                FullName = request.FullName.Trim(),
                PhoneNumber = phone,
                Email = request.Email,
                IdCardNumber = request.IdCardNumber,
                IsActive = true,
            };
            db.Clients.Add(client);
        }

        var cc = new ContractClient
        {
            Id = Guid.NewGuid(),
            ContractId = contract.Id,
            ClientId = client.Id,
            PropertyId = contract.PropertyId,
            Name = request.FullName.Trim(),
            IsLandlordClient = false,
            MoveInDate = request.MoveInDate ?? clock.Today,
            IsActiveInContract = true,
        };
        db.ContractClients.Add(cc);
        await db.SaveChangesAsync(ct);
        return ToDto(cc, client.PhoneNumber);
    }

    public async Task<IReadOnlyList<ContractClientDto>> ListByContractAsync(Guid contractId, bool activeOnly, CancellationToken ct = default)
    {
        if (!await db.Contracts.AnyAsync(c => c.Id == contractId, ct))
            throw new NotFoundException("Hợp đồng không tồn tại");
        var query = db.ContractClients.AsNoTracking().Include(x => x.Client).Where(x => x.ContractId == contractId);
        if (activeOnly) query = query.Where(x => x.IsActiveInContract);
        var list = await query.OrderByDescending(x => x.IsLandlordClient).ThenBy(x => x.Name).ToListAsync(ct);
        return list.Select(x => ToDto(x, x.Client.PhoneNumber)).ToList();
    }

    public async Task<ContractClientDto> UpdateAsync(UpdateContractClientRequest request, CancellationToken ct = default)
    {
        var cc = await LoadAsync(request.Id, ct);
        cc.Name = request.FullName.Trim();
        cc.MoveInDate = request.MoveInDate ?? cc.MoveInDate;
        cc.Client.FullName = cc.Name;
        cc.Client.Email = request.Email;
        cc.Client.IdCardNumber = request.IdCardNumber;
        await db.SaveChangesAsync(ct);
        return ToDto(cc, cc.Client.PhoneNumber);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var cc = await LoadAsync(id, ct);
        if (cc.IsLandlordClient) throw new BusinessException("Không thể xóa người thuê chính của hợp đồng");
        db.ContractClients.Remove(cc);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ContractClientDto> MoveOutAsync(Guid id, MoveOutContractClientRequest request, CancellationToken ct = default)
    {
        var cc = await LoadAsync(id, ct);
        if (cc.IsLandlordClient) throw new BusinessException("Không thể cho người thuê chính chuyển đi");
        cc.IsActiveInContract = false;
        cc.MoveOutDate = request.MoveOutDate;
        await db.SaveChangesAsync(ct);
        return ToDto(cc, cc.Client.PhoneNumber);
    }

    public async Task<ContractClientDto> MoveInAsync(Guid id, MoveInContractClientRequest request, CancellationToken ct = default)
    {
        var cc = await LoadAsync(id, ct);
        cc.IsActiveInContract = true;
        cc.MoveInDate = request.MoveInDate;
        cc.MoveOutDate = null;
        await db.SaveChangesAsync(ct);
        return ToDto(cc, cc.Client.PhoneNumber);
    }

    private async Task<ContractClient> LoadAsync(Guid id, CancellationToken ct)
    {
        var cc = await db.ContractClients.Include(x => x.Client).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Người thuê không tồn tại");
        await guard.EnsurePropertyAccessAsync(cc.PropertyId, ct);
        return cc;
    }

    private static ContractClientDto ToDto(ContractClient x, string phone) =>
        new(x.Id, x.ClientId, x.Name, phone, x.IsLandlordClient, x.MoveInDate, x.MoveOutDate, x.IsActiveInContract);
}
