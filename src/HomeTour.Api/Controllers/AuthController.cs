using HomeTour.Application.Auth;
using HomeTour.Application.Common.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService auth) : ControllerBase
{
    private const string RefreshCookie = "refreshToken";
    private const string CookiePath = "/api/auth";

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<AuthResponse> Register(RegisterRequest request, CancellationToken ct) =>
        Respond(await auth.RegisterAsync(request, ct));

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<AuthResponse> Login(LoginRequest request, CancellationToken ct) =>
        Respond(await auth.LoginAsync(request, ct));

    [AllowAnonymous]
    [HttpPost("refresh-token")]
    public async Task<AuthResponse> Refresh([FromBody] RefreshTokenRequest? request, CancellationToken ct)
    {
        try
        {
            return Respond(await auth.RefreshAsync(ReadRefreshToken(request?.RefreshToken), ct));
        }
        catch (UnauthorizedException)
        {
            DeleteRefreshCookie();
            throw;
        }
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest? request, CancellationToken ct)
    {
        await auth.LogoutAsync(ReadRefreshToken(request?.RefreshToken), ct);
        DeleteRefreshCookie();
        return Ok(null);
    }

    [HttpGet("me")]
    public Task<AuthUserDto> Me(CancellationToken ct) => auth.GetMeAsync(ct);

    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await auth.ChangePasswordAsync(request, ReadRefreshToken(null), ct);
        return Ok(null);
    }

    // The httpOnly cookie wins; the body value is a fallback for Swagger and non-browser clients.
    private string? ReadRefreshToken(string? bodyToken) =>
        Request.Cookies.TryGetValue(RefreshCookie, out var cookie) && !string.IsNullOrWhiteSpace(cookie)
            ? cookie
            : bodyToken;

    // The refresh token is delivered only via the cookie, never in the response body.
    private AuthResponse Respond(AuthResult result)
    {
        Response.Cookies.Append(RefreshCookie, result.RefreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = CookiePath,
            Expires = new DateTimeOffset(DateTime.SpecifyKind(result.RefreshTokenExpiresAt, DateTimeKind.Utc)),
        });
        return new AuthResponse(result.AccessToken, result.AccessTokenExpiresAt, result.User);
    }

    private void DeleteRefreshCookie() =>
        Response.Cookies.Delete(RefreshCookie, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = CookiePath,
        });
}

public record AuthResponse(string AccessToken, DateTime AccessTokenExpiresAt, AuthUserDto User);
