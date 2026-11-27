using HomeTour.Application.Abstractions;
using HomeTour.Application.Common;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Common.Paging;
using HomeTour.Domain.Constants;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Properties;

public class PropertyAppService(IAppDbContext db, ICurrentUser currentUser, IPropertyServiceManager serviceManager)
    : IPropertyService
{
    private static readonly FilterMap<Property> Filters = new()
    {
        ["provinceCode"] = (q, v) => q.Where(x => x.ProvinceCode == v),
        ["districtCode"] = (q, v) => q.Where(x => x.DistrictCode == v),
        ["wardCode"] = (q, v) => q.Where(x => x.WardCode == v),
    };

    private static readonly SortMap<Property> Sorts = new()
    {
        ["name"] = x => x.Name,
        ["createdAt"] = x => x.CreatedAt,
        ["totalRoom"] = x => x.TotalRoom,
        ["defaultRoomRent"] = x => x.DefaultRoomRent,
    };

    public async Task<PagedResult<PropertyDto>> ListAsync(PagedQuery query, CancellationToken ct = default)
    {
        var page = await db.Properties.AsNoTracking().ToPagedResultAsync(
            query, Filters, Sorts,
            q => q.OrderBy(x => x.Name),
            (q, key) =>
            {
                var k = key.ToLower();
                return q.Where(x => x.Name.ToLower().Contains(k) || x.Address.ToLower().Contains(k));
            }, ct);

        var dtos = await ToDtosAsync(page.Items, ct);
        return new PagedResult<PropertyDto>(dtos, page.Total, page.Limit, page.Offset);
    }

    public async Task<PropertyDetailDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var property = await db.Properties.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException();
        return await ToDetailAsync(property, ct);
    }

    public async Task<PropertyDetailDto> CreateAsync(PropertyRequest request, CancellationToken ct = default)
    {
        var me = currentUser.UserId ?? throw new UnauthorizedException();

        await using var tx = await db.BeginTransactionAsync(ct);
        var property = new Property { OwnerId = me };
        Apply(property, request);
        db.Properties.Add(property);

        var rooms = RoomGenerator.Generate(property.TotalRoom, property.NumberFloor, property.DefaultRoomRent,
            property.PaymentDate);
        foreach (var room in rooms) room.Property = property;
        db.Rooms.AddRange(rooms);

        // EF assigns the key on Add, so the manager can map services to the new property id.
        await serviceManager.CreateOrUpdateAsync(request.Services, property.Id, null, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await GetAsync(property.Id, ct);
    }

    public async Task<PropertyDetailDto> UpdateAsync(PropertyRequest request, CancellationToken ct = default)
    {
        var id = request.Id ?? throw new NotFoundException();
        var property = await db.Properties.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException();

        await using var tx = await db.BeginTransactionAsync(ct);
        Apply(property, request);
        await serviceManager.CreateOrUpdateAsync(request.Services, property.Id, request.RemoveServiceIds, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await GetAsync(property.Id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var property = await db.Properties.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException();

        var blockedContracts = StatusGroups.SLOT_BLOCKING_CONTRACT_STATUSES
            .Append(ContractStatus.EXPIRED).ToList();
        var debtInvoices = StatusGroups.DEBT_INVOICE_STATUSES.ToList();
        var blocked = await db.Contracts.AnyAsync(
                c => c.PropertyId == id && blockedContracts.Contains(c.Status), ct)
            || await db.Invoices.AnyAsync(
                i => i.PropertyId == id && debtInvoices.Contains(i.Status), ct);
        if (blocked)
            throw new BusinessException("Tài sản còn hợp đồng hoặc hóa đơn chưa xử lý, không thể xóa");

        await using var tx = await db.BeginTransactionAsync(ct);
        // Room -> Property is Restrict, so children are removed explicitly.
        db.Rooms.RemoveRange(await db.Rooms.Where(r => r.PropertyId == id).ToListAsync(ct));
        db.PropertyServices.RemoveRange(await db.PropertyServices.Where(s => s.PropertyId == id).ToListAsync(ct));
        db.Properties.Remove(property);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<ComboItem>> ComboAsync(CancellationToken ct = default)
    {
        var items = await db.Properties.AsNoTracking().OrderBy(x => x.Name).ToListAsync(ct);
        var dtos = await ToDtosAsync(items, ct);
        return dtos.Select(d => new ComboItem(d.Name, d.Id.ToString(), d)).ToList();
    }

    private static void Apply(Property p, PropertyRequest r)
    {
        p.Name = r.Name.Trim();
        p.Address = r.Address.Trim();
        p.ProvinceCode = r.ProvinceCode;
        p.DistrictCode = r.DistrictCode;
        p.WardCode = r.WardCode;
        p.Latitude = r.Latitude;
        p.Longitude = r.Longitude;
        p.DefaultRoomRent = r.DefaultRoomRent;
        p.NumberFloor = r.NumberFloor;
        p.TotalRoom = r.TotalRoom;
        p.PaymentDate = r.PaymentDate.HasValue ? (int)r.PaymentDate.Value : RoomGenerator.DefaultPaymentDueDay;
    }

    private async Task<List<PropertyDto>> ToDtosAsync(IReadOnlyList<Property> items, CancellationToken ct)
    {
        if (items.Count == 0) return [];

        var ids = items.Select(x => x.Id).ToList();
        var counts = await db.Rooms.AsNoTracking()
            .Where(r => ids.Contains(r.PropertyId))
            .GroupBy(r => r.PropertyId)
            .Select(g => new
            {
                PropertyId = g.Key,
                Total = g.Count(),
                Occupied = g.Count(r => r.Status == RoomStatus.OCCUPIED),
            })
            .ToDictionaryAsync(x => x.PropertyId, ct);

        var provinceCodes = items.Select(x => x.ProvinceCode).Where(c => c != null).Distinct().ToList();
        var districtCodes = items.Select(x => x.DistrictCode).Where(c => c != null).Distinct().ToList();
        var wardCodes = items.Select(x => x.WardCode).Where(c => c != null).Distinct().ToList();
        var provinces = await db.Provinces.AsNoTracking().Where(x => provinceCodes.Contains(x.Code))
            .ToDictionaryAsync(x => x.Code, x => x.FullName, ct);
        var districts = await db.Districts.AsNoTracking().Where(x => districtCodes.Contains(x.Code))
            .ToDictionaryAsync(x => x.Code, x => x.FullName, ct);
        var wards = await db.Wards.AsNoTracking().Where(x => wardCodes.Contains(x.Code))
            .ToDictionaryAsync(x => x.Code, x => x.FullName, ct);

        return items.Select(p =>
        {
            counts.TryGetValue(p.Id, out var c);
            var status = c is null || c.Total == 0 ? PropertyRoomsStatus.EMPTY
                : c.Occupied == c.Total ? PropertyRoomsStatus.FULL
                : PropertyRoomsStatus.PARTIAL;
            var parts = new[]
            {
                p.Address,
                Lookup(wards, p.WardCode),
                Lookup(districts, p.DistrictCode),
                Lookup(provinces, p.ProvinceCode),
            }.Where(s => !string.IsNullOrWhiteSpace(s));
            return new PropertyDto(p.Id, p.Name, p.Address, string.Join(" - ", parts), p.ProvinceCode,
                p.DistrictCode, p.WardCode, p.Latitude, p.Longitude, p.DefaultRoomRent, p.NumberFloor,
                p.TotalRoom, p.PaymentDate, status);
        }).ToList();
    }

    private static string? Lookup(Dictionary<string, string> map, string? code) =>
        code is not null && map.TryGetValue(code, out var name) ? name : null;

    private async Task<PropertyDetailDto> ToDetailAsync(Property property, CancellationToken ct)
    {
        var dto = (await ToDtosAsync([property], ct))[0];
        var services = await db.PropertyServices.AsNoTracking()
            .Where(s => s.PropertyId == property.Id)
            .OrderBy(s => s.Name)
            .Select(s => new PropertyServiceDto(s.Id, s.ServiceId, s.Name, s.Price, s.CalculationMethod))
            .ToListAsync(ct);
        return new PropertyDetailDto(dto.Id, dto.Name, dto.Address, dto.FullAddress, dto.ProvinceCode,
            dto.DistrictCode, dto.WardCode, dto.Latitude, dto.Longitude, dto.DefaultRoomRent, dto.NumberFloor,
            dto.TotalRoom, dto.PaymentDate, dto.StatusRooms, services);
    }
}
