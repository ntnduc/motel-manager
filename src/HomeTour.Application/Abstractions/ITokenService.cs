using HomeTour.Domain.Entities;

namespace HomeTour.Application.Abstractions;

public record AccessTokenResult(string Token, DateTime ExpiresAt);

/// <summary>A freshly generated refresh token: Raw goes to the client, Hash is stored.</summary>
public record RefreshTokenResult(string Raw, string Hash, DateTime ExpiresAt);

public interface ITokenService
{
    /// <summary>Creates a signed JWT with <c>sub</c> and <c>username</c> claims.</summary>
    AccessTokenResult CreateAccessToken(User user);

    /// <summary>Generates 64 random bytes (base64url) with its SHA-256 hash and expiry.</summary>
    RefreshTokenResult CreateRefreshToken();

    /// <summary>SHA-256 hash (hex, lowercase) of a raw refresh token.</summary>
    string HashRefreshToken(string raw);
}
