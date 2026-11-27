namespace HomeTour.Application.Auth;

public interface IAuthService
{
    Task<AuthResult> RegisterAsync(RegisterRequest request, CancellationToken ct = default);

    Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken ct = default);

    /// <summary>Rotates the refresh token. Reusing a revoked token revokes its whole chain and fails with 401.</summary>
    Task<AuthResult> RefreshAsync(string? rawRefreshToken, CancellationToken ct = default);

    /// <summary>Revokes the given refresh token if it belongs to the current user.</summary>
    Task LogoutAsync(string? rawRefreshToken, CancellationToken ct = default);

    Task<AuthUserDto> GetMeAsync(CancellationToken ct = default);

    /// <summary>Changes the password and revokes all refresh tokens except the one passed in.</summary>
    Task ChangePasswordAsync(ChangePasswordRequest request, string? currentRawRefreshToken, CancellationToken ct = default);
}
