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
    IClock clock,
    ICurrentUser currentUser) : IAuthService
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

    public async Task<AuthResult> RefreshAsync(string? rawRefreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken)) throw new UnauthorizedException();

        var hash = tokens.HashRefreshToken(rawRefreshToken);
        var stored = await db.RefreshTokens.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null) throw new UnauthorizedException();

        var now = clock.Now;
        if (stored.RevokedAt is not null)
        {
            // Reuse of a revoked token: assume theft and revoke every token in the chain.
            await RevokeChainAsync(stored, now, ct);
            throw new UnauthorizedException();
        }
        if (stored.ExpiresAt <= now || !stored.User.IsActive) throw new UnauthorizedException();

        var result = IssueTokens(stored.User, out var replacement);
        stored.RevokedAt = now;
        stored.ReplacedByToken = replacement;
        await db.SaveChangesAsync(ct);
        return result;
    }

    public async Task LogoutAsync(string? rawRefreshToken, CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        if (string.IsNullOrWhiteSpace(rawRefreshToken)) return;

        var hash = tokens.HashRefreshToken(rawRefreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash && t.UserId == userId, ct);
        if (stored is null || stored.RevokedAt is not null) return;

        stored.RevokedAt = clock.Now;
        await db.SaveChangesAsync(ct);
    }

    public async Task<AuthUserDto> GetMeAsync(CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null || !user.IsActive) throw new UnauthorizedException();
        return ToDto(user);
    }

    public async Task ChangePasswordAsync(
        ChangePasswordRequest request, string? currentRawRefreshToken, CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw new UnauthorizedException();

        if (!hasher.Verify(user.PasswordHash, request.CurrentPassword))
            throw new BusinessException("Mật khẩu hiện tại không đúng");

        user.PasswordHash = hasher.Hash(request.NewPassword);

        var keepHash = string.IsNullOrWhiteSpace(currentRawRefreshToken)
            ? null
            : tokens.HashRefreshToken(currentRawRefreshToken);
        var now = clock.Now;
        var others = await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.TokenHash != keepHash)
            .ToListAsync(ct);
        foreach (var t in others) t.RevokedAt = now;

        await db.SaveChangesAsync(ct);
    }

    // Revokes the whole chain of the reused token: descendants (via ReplacedByTokenId) and ancestors.
    private async Task RevokeChainAsync(RefreshToken reused, DateTime now, CancellationToken ct)
    {
        var all = await db.RefreshTokens.Where(t => t.UserId == reused.UserId).ToListAsync(ct);
        var byId = all.ToDictionary(t => t.Id);
        var chain = new HashSet<Guid> { reused.Id };

        var forward = reused;
        while (forward.ReplacedByTokenId is { } nextId && byId.TryGetValue(nextId, out var next) && chain.Add(next.Id))
            forward = next;

        var back = reused;
        while (all.FirstOrDefault(t => t.ReplacedByTokenId == back.Id) is { } prev && chain.Add(prev.Id))
            back = prev;

        foreach (var t in all.Where(t => chain.Contains(t.Id) && t.RevokedAt is null)) t.RevokedAt = now;
        await db.SaveChangesAsync(ct);
    }

    private static AuthUserDto ToDto(User user) =>
        new(user.Id, user.Username, user.FullName, user.Email, user.Phone);

    private AuthResult IssueTokens(User user) => IssueTokens(user, out _);

    // Creates the access token and a stored (hashed) refresh token; the caller saves changes.
    private AuthResult IssueTokens(User user, out RefreshToken entity)
    {
        var access = tokens.CreateAccessToken(user);
        var refresh = tokens.CreateRefreshToken();
        entity = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refresh.Hash,
            ExpiresAt = refresh.ExpiresAt,
        };
        db.RefreshTokens.Add(entity);

        return new AuthResult(access.Token, access.ExpiresAt, refresh.Raw, refresh.ExpiresAt, ToDto(user));
    }
}
