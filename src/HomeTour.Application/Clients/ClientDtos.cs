namespace HomeTour.Application.Clients;

public class ClientRequest
{
    /// <summary>Required for update (id in body), ignored on create.</summary>
    public Guid? Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    /// <summary>Normalized to +84 form before saving; unique per owner.</summary>
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? IdCardNumber { get; set; }
    public string? PermanentAddress { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? ProfilePictureURL { get; set; }
    /// <summary>Null = true on create, unchanged on update.</summary>
    public bool? IsActive { get; set; }
    public string? Notes { get; set; }
}

public record ClientDto(
    Guid Id,
    string FullName,
    string PhoneNumber,
    string? Email,
    string? IdCardNumber,
    string? PermanentAddress,
    DateOnly? DateOfBirth,
    string? ProfilePictureURL,
    bool IsActive,
    string? Notes,
    DateTime CreatedAt);

public record ClientComboExtra(string PhoneNumber, string? IdCardNumber);
