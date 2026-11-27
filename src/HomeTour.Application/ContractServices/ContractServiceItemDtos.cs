using HomeTour.Domain.Enums;

namespace HomeTour.Application.ContractServices;

public class UpdateContractServiceRequest
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public ServiceCalculationMethod CalculationMethod { get; set; }
    public bool IsEnabled { get; set; } = true;
    public decimal? HelperValue { get; set; }
    public string? Notes { get; set; }
}

public class ToggleContractServiceRequest
{
    public bool IsEnabled { get; set; }
}

public class UpdateContractServicePriceRequest
{
    public decimal Price { get; set; }
}
