using HomeTour.Application.Abstractions;
using HomeTour.Application.Common;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Common.Paging;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Clients;

public class ClientService(IAppDbContext db, ICurrentUser currentUser) : IClientService
{
    private const string PhoneTaken = "Số điện thoại đã được sử dụng!";

    // Contracts that still hold the client (spec section 10, Clients).
    private static readonly ContractStatus[] DeleteBlockingStatuses =
        [ContractStatus.ACTIVE, ContractStatus.PENDING_START, ContractStatus.WAITING_PAYMENT_INVOICE];

    private static readonly FilterMap<Client> Filters = new()
    {
        ["isActive"] = (q, v) => bool.TryParse(v, out var b) ? q.Where(x => x.IsActive == b) : q,
    };

    private static readonly SortMap<Client> Sorts = new()
    {
        ["fullName"] = x => x.FullName,
        ["phoneNumber"] = x => x.PhoneNumber,
        ["createdAt"] = x => x.CreatedAt,
    };

    public async Task<PagedResult<ClientDto>> ListAsync(PagedQuery query, CancellationToken ct = default)
    {
        var page = await db.Clients.AsNoTracking().ToPagedResultAsync(
            query, Filters, Sorts,
            q => q.OrderBy(x => x.FullName).ThenBy(x => x.PhoneNumber),
            (q, key) =>
            {
                var k = key.ToLower();
                var digits = new string(key.Where(char.IsAsciiDigit).ToArray());
                // "0912..." should match the stored "+84912...": search on the digits after the leading 0.
                var phoneKey = digits.StartsWith('0') ? digits[1..] : digits;
                return q.Where(x => x.FullName.ToLower().Contains(k)
                    || (phoneKey.Length > 0 && x.PhoneNumber.Contains(phoneKey))
                    || (x.IdCardNumber != null && x.IdCardNumber.Contains(k)));
            }, ct);
        return new PagedResult<ClientDto>(page.Items.Select(ToDto).ToList(), page.Total, page.Limit, page.Offset);
    }

    public async Task<ClientDto> GetAsync(Guid id, CancellationToken ct = default) =>
        ToDto(await db.Clients.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct)
              ?? throw new NotFoundException());

    public async Task<ClientDto> CreateAsync(ClientRequest request, CancellationToken ct = default)
    {
        var ownerId = currentUser.UserId ?? throw new UnauthorizedException();
        var client = new Client { OwnerId = ownerId, IsActive = request.IsActive ?? true };
        await ApplyAsync(client, request, ct);
        db.Clients.Add(client);
        await db.SaveChangesAsync(ct);
        return ToDto(client);
    }

    public async Task<ClientDto> UpdateAsync(ClientRequest request, CancellationToken ct = default)
    {
        var id = request.Id ?? throw new NotFoundException();
        var client = await db.Clients.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException();
        if (request.IsActive is { } active) client.IsActive = active;
        await ApplyAsync(client, request, ct);
        await db.SaveChangesAsync(ct);
        return ToDto(client);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var client = await db.Clients.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException();

        if (await db.ContractClients.AnyAsync(cc => cc.ClientId == id
                && DeleteBlockingStatuses.Contains(cc.Contract.Status), ct))
            throw new BusinessException("Khách thuê đang có hợp đồng hiệu lực, không thể xóa");

        // ContractClient -> Client is a Restrict FK: keep clients referenced by past contracts, just deactivate them.
        if (await db.ContractClients.AnyAsync(cc => cc.ClientId == id, ct))
            client.IsActive = false;
        else
            db.Clients.Remove(client);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ComboItem>> ComboAsync(CancellationToken ct = default)
    {
        var clients = await db.Clients.AsNoTracking().Where(c => c.IsActive)
            .OrderBy(c => c.FullName).ThenBy(c => c.PhoneNumber).ToListAsync(ct);
        return clients.Select(c => new ComboItem(c.FullName, c.Id.ToString(),
            new ClientComboExtra(c.PhoneNumber, c.IdCardNumber))).ToList();
    }

    private async Task ApplyAsync(Client c, ClientRequest req, CancellationToken ct)
    {
        var phone = PhoneNormalizer.Normalize(req.PhoneNumber)
            ?? throw new ValidationException(new Dictionary<string, string[]>
            {
                ["phoneNumber"] = ["Số điện thoại không hợp lệ"],
            });
        // Ownership filter scopes the check to the current owner: unique(ownerId, phoneNumber).
        if (await db.Clients.AnyAsync(x => x.Id != c.Id && x.PhoneNumber == phone, ct))
            throw new ConflictException(PhoneTaken);

        c.FullName = req.FullName.Trim();
        c.PhoneNumber = phone;
        c.Email = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim().ToLowerInvariant();
        c.IdCardNumber = string.IsNullOrWhiteSpace(req.IdCardNumber) ? null : req.IdCardNumber.Trim();
        c.PermanentAddress = req.PermanentAddress?.Trim();
        c.DateOfBirth = req.DateOfBirth;
        c.ProfilePictureURL = req.ProfilePictureURL;
        c.Notes = req.Notes;
    }

    private static ClientDto ToDto(Client c) => new(
        c.Id, c.FullName, c.PhoneNumber, c.Email, c.IdCardNumber, c.PermanentAddress, c.DateOfBirth,
        c.ProfilePictureURL, c.IsActive, c.Notes, c.CreatedAt);
}
