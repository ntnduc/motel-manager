using HomeTour.Application.Abstractions;
using HomeTour.Application.Common;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Common.Paging;
using HomeTour.Application.Files;
using HomeTour.Domain.Constants;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Rooms;

public class RoomAppService(IAppDbContext db, IPropertyAccessGuard guard, IRoomSignalQuery signals, IClock clock)
    : IRoomService
{
    private static readonly FilterMap<Room> Filters = new()
    {
        ["propertyId"] = (q, v) => FilterParse.Guid(v, out var id) ? q.Where(x => x.PropertyId == id) : q,
        ["status"] = (q, v) => FilterParse.Enum<RoomStatus>(v, out var s) ? q.Where(x => x.Status == s) : q,
        ["floor"] = (q, v) => int.TryParse(v, out var f) ? q.Where(x => x.Floor == f) : q,
    };

    private static readonly RoomStatus[] ManualStatuses =
        [RoomStatus.AVAILABLE, RoomStatus.MAINTENANCE, RoomStatus.UNAVAILABLE];

    private static readonly SortMap<Room> Sorts = new()
    {
        ["name"] = x => x.Name,
        ["rentAmount"] = x => x.RentAmount,
        ["status"] = x => x.Status,
        ["createdAt"] = x => x.CreatedAt,
    };

    public async Task<PagedResult<RoomDto>> ListAsync(PagedQuery query, CancellationToken ct = default)
    {
        // An explicit foreign propertyId filter is a 403, not an empty page.
        if (query.Filters.TryGetValue("propertyId", out var pid) && Guid.TryParse(pid, out var propertyId))
            await guard.EnsurePropertyAccessAsync(propertyId, ct);

        var page = await db.Rooms.AsNoTracking().Include(r => r.Property).ToPagedResultAsync(
            query, Filters, Sorts,
            q => q.OrderBy(x => x.Property.Name).ThenBy(x => x.Name),
            (q, key) =>
            {
                var k = key.ToLower();
                return q.Where(x => x.Name.ToLower().Contains(k) || x.Property.Name.ToLower().Contains(k));
            }, ct);

        var actions = await EvaluateAsync(page.Items.Select(r => r.Id).ToList(), ct);
        var images = await ImageUrlsAsync(page.Items, ct);
        var dtos = page.Items.Select(r => ToDto(r, r.Property.Name, actions.GetValueOrDefault(r.Id),
            r.ImageCollectionId is { } cid ? images.GetValueOrDefault(cid) : null)).ToList();
        return new PagedResult<RoomDto>(dtos, page.Total, page.Limit, page.Offset);
    }

    public async Task<RoomDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var room = await db.Rooms.AsNoTracking().Include(r => r.Property).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException();
        var actions = await EvaluateAsync([room.Id], ct);
        var images = await ImageUrlsAsync([room], ct);
        return ToDto(room, room.Property.Name, actions.GetValueOrDefault(room.Id),
            room.ImageCollectionId is { } cid ? images.GetValueOrDefault(cid) : null);
    }

    public async Task<RoomDto> CreateAsync(RoomRequest request, CancellationToken ct = default)
    {
        var propertyId = request.PropertyId ?? throw new NotFoundException();
        await guard.EnsurePropertyAccessAsync(propertyId, ct);

        var room = new Room { PropertyId = propertyId, Status = RoomStatus.AVAILABLE };
        Apply(room, request);
        db.Rooms.Add(room);
        await db.SaveChangesAsync(ct);
        return await GetAsync(room.Id, ct);
    }

    public async Task<RoomDto> UpdateAsync(RoomRequest request, CancellationToken ct = default)
    {
        var id = request.Id ?? throw new NotFoundException();
        var room = await db.Rooms.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException();
        if (request.Status is { } target && target != room.Status)
        {
            // OCCUPIED/PENDING_DEPOSIT are owned by the contract flow.
            if (!ManualStatuses.Contains(room.Status) || !ManualStatuses.Contains(target))
                throw new BusinessException("Không thể đổi trạng thái phòng đang có hợp đồng");
            room.Status = target;
        }
        Apply(room, request);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var room = await db.Rooms.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException();

        // Contract -> Room and Invoice -> Room are Restrict FKs, so any referencing contract or invoice (even a
        // historical ENDED/TERMINATED one) would make the hard delete fail. Treat them all as a block.
        var blocked = await db.Contracts.AnyAsync(c => c.RoomId == id, ct)
            || await db.Invoices.AnyAsync(i => i.RoomId == id, ct);
        if (blocked)
            throw new BusinessException("Phòng còn hợp đồng hoặc hóa đơn chưa xử lý, không thể xóa");

        db.Rooms.Remove(room);
        await db.SaveChangesAsync(ct);
    }

    public async Task<RoomServicesDto> GetServicesAsync(Guid id, CancellationToken ct = default)
    {
        var room = await db.Rooms.AsNoTracking().Include(r => r.Property).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException();

        var latestContractId = await db.Contracts.AsNoTracking()
            .Where(c => c.RoomId == id)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(ct);

        List<RoomServiceDto> services;
        if (latestContractId is not null)
            services = await db.ContractServices.AsNoTracking()
                .Where(s => s.ContractId == latestContractId && s.IsEnabled)
                .OrderBy(s => s.Name)
                .Select(s => new RoomServiceDto(s.Id, null, s.Name, s.Price, s.CalculationMethod, s.IsEnabled,
                    s.HelperValue))
                .ToListAsync(ct);
        else
            services = await db.PropertyServices.AsNoTracking()
                .Where(s => s.PropertyId == room.PropertyId)
                .OrderBy(s => s.Name)
                .Select(s => new RoomServiceDto(s.Id, s.ServiceId, s.Name, s.Price, s.CalculationMethod, true, null))
                .ToListAsync(ct);

        return new RoomServicesDto(ToDto(room, room.Property.Name),
            new RoomPropertyRef(room.PropertyId, room.Property.Name), services);
    }

    public async Task<IReadOnlyList<ComboItem>> ComboContractableAsync(Guid? propertyId, CancellationToken ct = default)
    {
        if (propertyId is not null) await guard.EnsurePropertyAccessAsync(propertyId.Value, ct);

        var rentable = StatusGroups.RENTABLE_ROOM_STATUSES.ToList();
        var blocking = StatusGroups.SLOT_BLOCKING_CONTRACT_STATUSES.ToList();

        var query = db.Rooms.AsNoTracking().Include(r => r.Property)
            .Where(r => rentable.Contains(r.Status))
            .Where(r => !db.Contracts.Any(c => c.RoomId == r.Id && c.EndDate == null && blocking.Contains(c.Status)));
        if (propertyId is not null) query = query.Where(r => r.PropertyId == propertyId);

        var rooms = await query.OrderBy(r => r.Property.Name).ThenBy(r => r.Name).ToListAsync(ct);
        return rooms.Select(r => new ComboItem(r.Name, r.Id.ToString(),
            new RoomComboExtra(r.PropertyId, r.Property.Name, r.RentAmount, r.Status))).ToList();
    }

    private static void Apply(Room r, RoomRequest req)
    {
        r.Name = req.Name.Trim();
        r.Area = req.Area;
        r.RentAmount = req.RentAmount;
        r.MaxOccupancy = req.MaxOccupancy;
        r.Floor = req.Floor;
        r.DefaultDepositAmount = req.DefaultDepositAmount;
        r.DefaultPaymentDueDay = req.DefaultPaymentDueDay ?? RoomGenerator.DefaultPaymentDueDay;
        r.Description = req.Description;
        r.IsPrepaidRoom = req.IsPrepaidRoom;
        // Null keeps the current collection: it is normally attached by a room image upload (FileService).
        if (req.ImageCollectionId is not null) r.ImageCollectionId = req.ImageCollectionId;
    }

    // Collection id -> ordered image urls (soft-deleted files and collections are hidden by the query filters).
    private async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> ImageUrlsAsync(
        IEnumerable<Room> rooms, CancellationToken ct)
    {
        var collectionIds = rooms.Where(r => r.ImageCollectionId != null)
            .Select(r => r.ImageCollectionId!.Value).Distinct().ToList();
        if (collectionIds.Count == 0) return new Dictionary<Guid, IReadOnlyList<string>>();

        var files = await db.FileEntries.AsNoTracking()
            .Where(f => f.CollectionId != null && collectionIds.Contains(f.CollectionId.Value)
                && db.FileCollections.Any(c => c.Id == f.CollectionId))
            .OrderBy(f => f.Order)
            .Select(f => new { CollectionId = f.CollectionId!.Value, f.Id })
            .ToListAsync(ct);
        return files.GroupBy(f => f.CollectionId).ToDictionary(
            g => g.Key, g => (IReadOnlyList<string>)g.Select(f => FileService.UrlFor(f.Id)).ToList());
    }

    private async Task<IReadOnlyDictionary<Guid, RoomActionResult>> EvaluateAsync(
        IReadOnlyCollection<Guid> roomIds, CancellationToken ct)
    {
        var today = clock.Today;
        var map = await signals.GetAsync(roomIds, today, ct);
        return map.ToDictionary(x => x.Key, x => RoomActionEngine.Evaluate(x.Value, today));
    }

    private static RoomDto ToDto(Room r, string propertyName, RoomActionResult? actions = null,
        IReadOnlyList<string>? imageUrls = null) => new(
        r.Id, r.PropertyId, propertyName, r.Name, r.Area, r.RentAmount, r.MaxOccupancy, r.Status, r.Floor,
        r.DefaultDepositAmount, r.DefaultPaymentDueDay, r.Description, r.IsPrepaidRoom, r.ImageCollectionId,
        actions?.Actions ?? [], actions?.PendingTaskCount ?? 0, actions?.HasOverdueAlert ?? false,
        actions?.OverdueAlertMessage, imageUrls ?? []);
}
