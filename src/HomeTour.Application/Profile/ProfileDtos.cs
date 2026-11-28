namespace HomeTour.Application.Profile;

public record ProfileDto(
    Guid Id,
    string Username,
    string FullName,
    string? Email,
    string? Phone,
    Guid? AvatarFileId,
    string? AvatarUrl,
    DateTime CreatedAt);

public record UpdateProfileRequest(string FullName, string? Email, string? Phone);
