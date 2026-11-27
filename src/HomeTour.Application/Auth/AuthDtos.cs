namespace HomeTour.Application.Auth;

public record RegisterRequest(
    string Username,
    string Password,
    string ConfirmPassword,
    string FullName,
    string? Email,
    string? Phone);

public record LoginRequest(string Username, string Password);

public record AuthUserDto(Guid Id, string Username, string FullName, string? Email, string? Phone);

/// <summary>Raw refresh token is returned once; only its hash is stored. The controller decides cookie vs body.</summary>
public record AuthResult(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    AuthUserDto User);

/// <summary>Refresh/logout body fallback (Swagger); the httpOnly cookie takes precedence.</summary>
public record RefreshTokenRequest(string? RefreshToken);

public record ChangePasswordRequest(string CurrentPassword, string NewPassword, string ConfirmPassword);
