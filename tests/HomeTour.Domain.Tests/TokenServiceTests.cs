using System.IdentityModel.Tokens.Jwt;
using HomeTour.Application.Abstractions;
using HomeTour.Domain.Entities;
using HomeTour.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace HomeTour.Domain.Tests;

public class TokenServiceTests
{
    private class FixedClock : IClock
    {
        public DateTime Now { get; } = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public DateOnly Today => DateOnly.FromDateTime(Now);
    }

    private static JwtTokenService Create() => new(
        Options.Create(new JwtOptions { Secret = new string('k', 40) }), new FixedClock());

    [Fact]
    public void AccessToken_has_sub_username_and_60_minute_expiry()
    {
        var user = new User { Id = Guid.NewGuid(), Username = "alice" };
        var result = Create().CreateAccessToken(user);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);

        jwt.Claims.First(c => c.Type == "sub").Value.Should().Be(user.Id.ToString());
        jwt.Claims.First(c => c.Type == "username").Value.Should().Be("alice");
        result.ExpiresAt.Should().Be(new FixedClock().Now.AddMinutes(60));
    }

    [Fact]
    public void RefreshToken_is_64_random_bytes_hashed_with_sha256_and_expires_in_7_days()
    {
        var svc = Create();
        var a = svc.CreateRefreshToken();
        var b = svc.CreateRefreshToken();

        Microsoft.IdentityModel.Tokens.Base64UrlEncoder.DecodeBytes(a.Raw).Should().HaveCount(64);
        a.Raw.Should().NotBe(b.Raw);
        a.Hash.Should().HaveLength(64).And.Be(svc.HashRefreshToken(a.Raw));
        a.Hash.Should().NotBe(a.Raw);
        a.ExpiresAt.Should().Be(new FixedClock().Now.AddDays(7));
    }

    [Fact]
    public void PasswordHasher_verifies_correct_and_rejects_wrong_password()
    {
        var h = new PasswordHasherAdapter();
        var hash = h.Hash("Abcd1234");
        h.Verify(hash, "Abcd1234").Should().BeTrue();
        h.Verify(hash, "wrong").Should().BeFalse();
    }
}
