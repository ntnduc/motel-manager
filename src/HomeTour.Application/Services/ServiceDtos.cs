using HomeTour.Domain.Enums;

namespace HomeTour.Application.Services;

public record ServiceDto(
    Guid Id,
    string Name,
    ServiceCalculationMethod CalculationMethod,
    string Icon,
    string DefaultUnitName,
    bool IsDefaultSelected,
    decimal Price,
    Guid? OwnerId);
