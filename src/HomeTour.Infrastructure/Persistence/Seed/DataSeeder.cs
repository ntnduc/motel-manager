using System.Text.Json;
using System.Text.Json.Serialization;
using HomeTour.Application.Abstractions;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Infrastructure.Persistence.Seed;

/// <summary>Idempotent seeder: inserts only the missing rows of the services catalog, code configs and VN locations.</summary>
public class DataSeeder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly AppDbContext _db;

    private readonly IPasswordHasher _hasher;

    public DataSeeder(AppDbContext db, IPasswordHasher hasher)
    {
        _db = db;
        _hasher = hasher;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        await SeedServicesAndConfigsAsync(ct);
        await SeedLocationsAsync(ct);
        await SeedDemoAsync(ct);
    }

    /// <summary>Demo user (demo / Demo@123) with one property; keyed on username, property created only when the user has none.</summary>
    private async Task SeedDemoAsync(CancellationToken ct)
    {
        var user = await _db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Username == "demo", ct);
        if (user is null)
        {
            user = new User
            {
                Username = "demo",
                PasswordHash = _hasher.Hash("Demo@123"),
                FullName = "Người dùng Demo",
                Email = "demo@hometour.local",
                Phone = PhoneNormalizer.Normalize("0901234567"),
                IsActive = true,
            };
            _db.Users.Add(user);
            await _db.SaveChangesAsync(ct);
        }

        // The ownership query filter would hide rows when no user is signed in during seeding.
        if (await _db.Properties.IgnoreQueryFilters().AnyAsync(p => p.OwnerId == user.Id, ct)) return;

        var property = new Property
        {
            OwnerId = user.Id,
            Name = "Nhà trọ Hòa Bình",
            Address = "123 Lê Lợi",
            ProvinceCode = "79",
            DistrictCode = "760",
            WardCode = "26740",
            DefaultRoomRent = 3_000_000m,
            NumberFloor = 3,
            TotalRoom = 10,
            PaymentDate = 5,
        };

        var defaults = await _db.Services
            .Where(s => s.OwnerId == null && s.IsActive && s.IsDefaultSelected)
            .ToListAsync(ct);
        foreach (var s in defaults)
            property.PropertyServices.Add(new PropertyService
            {
                ServiceId = s.Id,
                Name = s.Name,
                Price = s.Price,
                CalculationMethod = s.CalculationMethod,
            });

        foreach (var room in RoomGenerator.Generate(property.TotalRoom, property.NumberFloor, property.DefaultRoomRent, property.PaymentDate))
            property.Rooms.Add(room);

        _db.Properties.Add(property);
        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedServicesAndConfigsAsync(CancellationToken ct)
    {
        var data = Load<ServicesFile>("services.json");

        // Idempotency key for system services: (ownerId null, nameSlug).
        var existingSlugs = (await _db.Services.Where(s => s.OwnerId == null).Select(s => s.NameSlug).ToListAsync(ct)).ToHashSet();
        foreach (var s in data.Services)
        {
            var slug = Slug.From(s.Name);
            if (!existingSlugs.Add(slug)) continue;
            _db.Services.Add(new Service
            {
                Name = s.Name,
                NameSlug = slug,
                CalculationMethod = s.CalculationMethod,
                Icon = s.Icon,
                DefaultUnitName = s.DefaultUnitName,
                IsDefaultSelected = s.IsDefaultSelected,
                IsActive = s.IsActive,
                Price = s.Price,
                OwnerId = null,
            });
        }

        // Idempotency key for default configs: (code, propertyId null).
        var existingCodes = (await _db.CodeConfigs.Where(c => c.PropertyId == null).Select(c => c.Code).ToListAsync(ct)).ToHashSet();
        foreach (var c in data.CodeConfigs)
        {
            if (!existingCodes.Add(c.Code)) continue;
            _db.CodeConfigs.Add(new CodeConfig
            {
                Code = c.Code,
                PropertyId = null,
                Prefix = string.Empty,
                Suffix = string.Empty,
                Format = c.Format,
                FormatDatePattern = c.FormatDatePattern,
                Length = c.Length,
                ResetType = c.ResetType,
            });
        }

        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedLocationsAsync(CancellationToken ct)
    {
        var data = Load<LocationsFile>("locations.json");

        var provinceCodes = (await _db.Provinces.Select(p => p.Code).ToListAsync(ct)).ToHashSet();
        var districtCodes = (await _db.Districts.Select(d => d.Code).ToListAsync(ct)).ToHashSet();
        var wardCodes = (await _db.Wards.Select(w => w.Code).ToListAsync(ct)).ToHashSet();

        foreach (var p in data.Provinces)
        {
            if (provinceCodes.Add(p.Code))
                _db.Provinces.Add(new Province { Code = p.Code, Name = p.Name, FullName = p.FullName });

            foreach (var d in p.Districts)
            {
                if (districtCodes.Add(d.Code))
                    _db.Districts.Add(new District { Code = d.Code, Name = d.Name, FullName = d.FullName, ProvinceCode = p.Code });

                foreach (var w in d.Wards)
                    if (wardCodes.Add(w.Code))
                        _db.Wards.Add(new Ward { Code = w.Code, Name = w.Name, FullName = w.FullName, DistrictCode = d.Code });
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    /// <summary>Reads an embedded JSON resource, independent of the working directory.</summary>
    private static T Load<T>(string fileName)
    {
        var asm = typeof(DataSeeder).Assembly;
        var resource = asm.GetManifestResourceNames().Single(n => n.EndsWith("." + fileName, StringComparison.Ordinal));
        using var stream = asm.GetManifestResourceStream(resource)!;
        return JsonSerializer.Deserialize<T>(stream, JsonOptions)!;
    }

    private sealed record ServicesFile(List<ServiceSeed> Services, List<CodeConfigSeed> CodeConfigs);

    private sealed record ServiceSeed(string Name, ServiceCalculationMethod CalculationMethod, string Icon,
        string DefaultUnitName, decimal Price, bool IsDefaultSelected, bool IsActive);

    private sealed record CodeConfigSeed(string Code, string Format, string FormatDatePattern, int Length, CodeResetType ResetType);

    private sealed record LocationsFile(List<ProvinceSeed> Provinces);

    private sealed record ProvinceSeed(string Code, string Name, string FullName, List<DistrictSeed> Districts);

    private sealed record DistrictSeed(string Code, string Name, string FullName, List<WardSeed> Wards);

    private sealed record WardSeed(string Code, string Name, string FullName);
}
