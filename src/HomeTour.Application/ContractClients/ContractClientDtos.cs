namespace HomeTour.Application.ContractClients;

public class AddContractClientRequest
{
    public Guid ContractId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? IdCardNumber { get; set; }
    /// <summary>Null = today.</summary>
    public DateOnly? MoveInDate { get; set; }
}

public class UpdateContractClientRequest
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? IdCardNumber { get; set; }
    public DateOnly? MoveInDate { get; set; }
}

public class MoveOutContractClientRequest
{
    public DateOnly MoveOutDate { get; set; }
}

public class MoveInContractClientRequest
{
    public DateOnly MoveInDate { get; set; }
}
