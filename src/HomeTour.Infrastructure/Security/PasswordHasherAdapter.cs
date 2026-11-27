using HomeTour.Application.Abstractions;
using HomeTour.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace HomeTour.Infrastructure.Security;

/// <summary>Wraps ASP.NET Core PasswordHasher (PBKDF2).</summary>
public class PasswordHasherAdapter : Application.Abstractions.IPasswordHasher
{
    private readonly PasswordHasher<User> _inner = new();

    public string Hash(string password) => _inner.HashPassword(null!, password);

    public bool Verify(string hash, string password) =>
        _inner.VerifyHashedPassword(null!, hash, password) != PasswordVerificationResult.Failed;
}
