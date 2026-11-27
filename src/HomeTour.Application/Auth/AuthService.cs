using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Auth;

public class AuthService(
    IAppDbContext db,
    ITokenService tokens,
    IPasswordHasher hasher,
    IClock clock) : IAuthService
{
    private const string InvalidCredentials = "Tên đăng nhập hoặc mật khẩu không đúng";

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var username = request.Username.Trim();
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        var phone = PhoneNormalizer.Normalize(request.Phone);

        var errors = new Dictionary<string, string[]>();
        if (await db.Users.AnyAsync(u => u.Username == username, ct))
            errors["username"] = ["Tên đăng nhập đã tồn tại"];
        if (email is not null && await db.Users.AnyAsync(u => u.Email == email, ct))
            errors["email"] = ["Email đã được sử dụng!"];
        if (phone is not null && await db.Users.AnyAsync(u => u.Phone == phone, ct))
            errors["phone"] = ["Số điện thoại đã được sử dụng!"];
        if (errors.Count > 0) throw new ValidationException(errors);

        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            PasswordHash = hasher.Hash(request.Password),
            FullName = request.FullName.Trim(),
            Email = email,
            Phone = phone,
        };
        db.Users.Add(user);

        var result = IssueTokens(user);
        await db.SaveChangesAsync(ct);
        return result;
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var username = request.Username.Trim();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username, ct);
        if (user is null) throw new UnauthorizedException(InvalidCredentials);

        var now = clock.Now;
        if (LoginLockout.IsLocked(user.LockoutEndAt, now))
            throw new UnauthorizedException("Tài khoản đã bị khóa");

        if (!hasher.Verify(user.PasswordHash, request.Password))
        {
            (user.FailedLoginCount, user.LockoutEndAt) =
                LoginLockout.RegisterFailure(user.FailedLoginCount, user.LockoutEndAt, now);
            await db.SaveChangesAsync(ct);
            throw new UnauthorizedException(InvalidCredentials);
        }

        // Checked after the password so inactive status is not revealed to someone without the credentials.
        if (!user.IsActive) throw new UnauthorizedException("Tài khoản đã bị khóa");

        user.FailedLoginCount = 0;
        user.LockoutEndAt = null;
        var result = IssueTokens(user);
        await db.SaveChangesAsync(ct);
        return result;
    }

    // Creates the access token and a stored (hashed) refresh token; the caller saves changes.
    private AuthResult IssueTokens(User user)
    {
        var access = tokens.CreateAccessToken(user);
        var refresh = tokens.CreateRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refresh.Hash,
            ExpiresAt = refresh.ExpiresAt,
        });

        return new AuthResult(
            access.Token,
            access.ExpiresAt,
            refresh.Raw,
            refresh.ExpiresAt,
            new AuthUserDto(user.Id, user.Username, user.FullName, user.Email, user.Phone));
    }
}
