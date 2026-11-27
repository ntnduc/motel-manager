using HomeTour.Application.Abstractions;
using HomeTour.Application.Auth;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Rules;
using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HomeTour.Domain.Tests;

public class LoginLockoutTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Four_failures_do_not_lock()
    {
        int count = 0;
        DateTime? end = null;
        for (var i = 0; i < 4; i++) (count, end) = LoginLockout.RegisterFailure(count, end, Now);

        count.Should().Be(4);
        end.Should().BeNull();
    }

    [Fact]
    public void Fifth_failure_locks_for_five_minutes_and_resets_counter()
    {
        var (count, end) = LoginLockout.RegisterFailure(4, null, Now);

        end.Should().Be(Now.AddMinutes(5));
        count.Should().Be(0);
        LoginLockout.IsLocked(end, Now.AddMinutes(4)).Should().BeTrue();
        LoginLockout.IsLocked(end, Now.AddMinutes(5)).Should().BeFalse();
    }

    [Fact]
    public void Expired_lockout_restarts_the_counter()
    {
        var (count, end) = LoginLockout.RegisterFailure(2, Now.AddMinutes(-1), Now);

        count.Should().Be(1);
        end.Should().BeNull();
    }

    [Fact]
    public void IsLocked_is_false_without_lockout()
        => LoginLockout.IsLocked(null, Now).Should().BeFalse();
}

public class AuthValidatorTests
{
    private readonly RegisterRequestValidator _validator = new();

    private static RegisterRequest Valid() => new("alice_01", "abcd1234", "abcd1234", "Alice", null, null);

    [Fact]
    public void Valid_request_passes() => _validator.Validate(Valid()).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("abc")]
    [InlineData("has space")]
    [InlineData("tên.có.dấu")]
    public void Invalid_username_is_rejected(string username)
    {
        var result = _validator.Validate(Valid() with { Username = username });
        result.Errors.Should().Contain(e => e.ErrorMessage == "Tên đăng nhập không hợp lệ");
    }

    [Theory]
    [InlineData("short1")]
    [InlineData("abcdefgh")]
    [InlineData("12345678")]
    public void Weak_password_is_rejected(string password)
    {
        var result = _validator.Validate(Valid() with { Password = password, ConfirmPassword = password });
        result.Errors.Should().Contain(e => e.ErrorMessage == "Mật khẩu tối thiểu 8 ký tự, gồm chữ và số");
    }

    [Fact]
    public void Mismatched_confirmation_is_rejected()
    {
        var result = _validator.Validate(Valid() with { ConfirmPassword = "different1" });
        result.Errors.Should().Contain(e => e.ErrorMessage == "Mật khẩu xác nhận không khớp");
    }

    [Fact]
    public void Bad_email_is_rejected() =>
        _validator.Validate(Valid() with { Email = "not-an-email" }).IsValid.Should().BeFalse();
}

public class AuthServiceTests
{
    private class MutableClock : IClock
    {
        public DateTime Now { get; set; } = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public DateOnly Today => DateOnly.FromDateTime(Now);
    }

    private readonly MutableClock _clock = new();
    private readonly AppDbContext _db = new(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private class FakeCurrentUser : ICurrentUser
    {
        public Guid? UserId { get; set; }
        public bool IsAuthenticated => UserId.HasValue;
    }

    private readonly FakeCurrentUser _user = new();

    private AuthService Create() => new(
        _db,
        new JwtTokenService(Options.Create(new JwtOptions { Secret = new string('k', 40) }), _clock),
        new PasswordHasherAdapter(),
        _clock,
        _user);

    private static RegisterRequest Reg(string username = "alice_01", string? email = null, string? phone = null) =>
        new(username, "abcd1234", "abcd1234", "Alice", email, phone);

    [Fact]
    public async Task Register_returns_tokens_and_stores_refresh_hash_only()
    {
        var result = await Create().RegisterAsync(Reg(phone: "0912345678"));

        result.AccessToken.Should().NotBeNullOrEmpty();
        result.User.Username.Should().Be("alice_01");
        result.User.Phone.Should().Be("+84912345678");
        var stored = await _db.RefreshTokens.SingleAsync();
        stored.TokenHash.Should().NotBe(result.RefreshToken);
        stored.UserId.Should().Be(result.User.Id);
    }

    [Fact]
    public async Task Register_duplicates_report_field_messages()
    {
        var svc = Create();
        await svc.RegisterAsync(Reg(email: "a@b.com", phone: "0912345678"));

        var act = () => svc.RegisterAsync(Reg(email: "a@b.com", phone: "0912345678"));
        var ex = (await act.Should().ThrowAsync<ValidationException>()).Which;

        ex.FieldErrors["username"].Should().Contain("Tên đăng nhập đã tồn tại");
        ex.FieldErrors["email"].Should().Contain("Email đã được sử dụng!");
        ex.FieldErrors["phone"].Should().Contain("Số điện thoại đã được sử dụng!");
    }

    [Fact]
    public async Task Login_with_wrong_username_or_password_gives_same_401_message()
    {
        var svc = Create();
        await svc.RegisterAsync(Reg());

        var noUser = await FluentActions.Awaiting(() => svc.LoginAsync(new LoginRequest("nobody", "abcd1234")))
            .Should().ThrowAsync<UnauthorizedException>();
        var badPwd = await FluentActions.Awaiting(() => svc.LoginAsync(new LoginRequest("alice_01", "wrong")))
            .Should().ThrowAsync<UnauthorizedException>();

        noUser.Which.Message.Should().Be("Tên đăng nhập hoặc mật khẩu không đúng");
        badPwd.Which.Message.Should().Be("Tên đăng nhập hoặc mật khẩu không đúng");
        badPwd.Which.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task Five_failures_lock_the_account_even_for_correct_password_until_expiry()
    {
        var svc = Create();
        await svc.RegisterAsync(Reg());
        for (var i = 0; i < 5; i++)
            await FluentActions.Awaiting(() => svc.LoginAsync(new LoginRequest("alice_01", "wrong")))
                .Should().ThrowAsync<UnauthorizedException>();

        var locked = await FluentActions.Awaiting(() => svc.LoginAsync(new LoginRequest("alice_01", "abcd1234")))
            .Should().ThrowAsync<UnauthorizedException>();
        locked.Which.Message.Should().Be("Tài khoản đã bị khóa");

        _clock.Now = _clock.Now.AddMinutes(5);
        var ok = await svc.LoginAsync(new LoginRequest("alice_01", "abcd1234"));
        ok.User.Username.Should().Be("alice_01");
    }

    [Fact]
    public async Task Successful_login_resets_failure_counter()
    {
        var svc = Create();
        await svc.RegisterAsync(Reg());
        for (var i = 0; i < 3; i++)
            await FluentActions.Awaiting(() => svc.LoginAsync(new LoginRequest("alice_01", "wrong")))
                .Should().ThrowAsync<UnauthorizedException>();

        await svc.LoginAsync(new LoginRequest("alice_01", "abcd1234"));

        (await _db.Users.SingleAsync()).FailedLoginCount.Should().Be(0);
    }

    [Fact]
    public async Task Inactive_user_gets_locked_account_message()
    {
        var svc = Create();
        await svc.RegisterAsync(Reg());
        (await _db.Users.SingleAsync()).IsActive = false;
        await _db.SaveChangesAsync();

        var ex = await FluentActions.Awaiting(() => svc.LoginAsync(new LoginRequest("alice_01", "abcd1234")))
            .Should().ThrowAsync<UnauthorizedException>();
        ex.Which.Message.Should().Be("Tài khoản đã bị khóa");
    }

    [Fact]
    public async Task Refresh_rotates_token_and_links_replacement()
    {
        var svc = Create();
        var first = await svc.RegisterAsync(Reg());

        var second = await svc.RefreshAsync(first.RefreshToken);

        second.RefreshToken.Should().NotBe(first.RefreshToken);
        var tokens = await _db.RefreshTokens.ToListAsync();
        var old = tokens.Single(t => t.RevokedAt != null);
        var fresh = tokens.Single(t => t.RevokedAt == null);
        old.ReplacedByTokenId.Should().Be(fresh.Id);
    }

    [Fact]
    public async Task Refresh_with_unknown_expired_or_missing_token_is_401()
    {
        var svc = Create();
        var first = await svc.RegisterAsync(Reg());

        await FluentActions.Awaiting(() => svc.RefreshAsync(null)).Should().ThrowAsync<UnauthorizedException>();
        await FluentActions.Awaiting(() => svc.RefreshAsync("bogus")).Should().ThrowAsync<UnauthorizedException>();

        _clock.Now = first.RefreshTokenExpiresAt.AddSeconds(1);
        await FluentActions.Awaiting(() => svc.RefreshAsync(first.RefreshToken)).Should().ThrowAsync<UnauthorizedException>();
    }

    [Fact]
    public async Task Reusing_a_rotated_token_revokes_the_whole_chain()
    {
        var svc = Create();
        var t1 = await svc.RegisterAsync(Reg());
        var t2 = await svc.RefreshAsync(t1.RefreshToken);
        var t3 = await svc.RefreshAsync(t2.RefreshToken);

        var ex = await FluentActions.Awaiting(() => svc.RefreshAsync(t1.RefreshToken))
            .Should().ThrowAsync<UnauthorizedException>();
        ex.Which.StatusCode.Should().Be(401);

        (await _db.RefreshTokens.CountAsync()).Should().Be(3);
        (await _db.RefreshTokens.AllAsync(t => t.RevokedAt != null)).Should().BeTrue();
        await FluentActions.Awaiting(() => svc.RefreshAsync(t3.RefreshToken)).Should().ThrowAsync<UnauthorizedException>();
    }

    [Fact]
    public async Task Reuse_does_not_touch_other_sessions()
    {
        var svc = Create();
        await svc.RegisterAsync(Reg());
        var a = await svc.LoginAsync(new LoginRequest("alice_01", "abcd1234"));
        var b = await svc.LoginAsync(new LoginRequest("alice_01", "abcd1234"));
        await svc.RefreshAsync(a.RefreshToken);

        await FluentActions.Awaiting(() => svc.RefreshAsync(a.RefreshToken)).Should().ThrowAsync<UnauthorizedException>();

        (await svc.RefreshAsync(b.RefreshToken)).AccessToken.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Logout_revokes_the_token_so_refresh_fails()
    {
        var svc = Create();
        var reg = await svc.RegisterAsync(Reg());
        _user.UserId = reg.User.Id;

        await svc.LogoutAsync(reg.RefreshToken);

        (await _db.RefreshTokens.SingleAsync()).RevokedAt.Should().NotBeNull();
        await FluentActions.Awaiting(() => svc.RefreshAsync(reg.RefreshToken)).Should().ThrowAsync<UnauthorizedException>();
    }

    [Fact]
    public async Task Logout_ignores_tokens_of_other_users()
    {
        var svc = Create();
        var alice = await svc.RegisterAsync(Reg());
        var bob = await svc.RegisterAsync(Reg("bob_0001"));
        _user.UserId = bob.User.Id;

        await svc.LogoutAsync(alice.RefreshToken);

        (await _db.RefreshTokens.Where(t => t.UserId == alice.User.Id).SingleAsync()).RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Me_returns_current_user_and_requires_login()
    {
        var svc = Create();
        var reg = await svc.RegisterAsync(Reg());

        await FluentActions.Awaiting(() => svc.GetMeAsync()).Should().ThrowAsync<UnauthorizedException>();
        _user.UserId = reg.User.Id;
        (await svc.GetMeAsync()).Username.Should().Be("alice_01");
    }

    [Fact]
    public async Task ChangePassword_with_wrong_current_password_fails()
    {
        var svc = Create();
        _user.UserId = (await svc.RegisterAsync(Reg())).User.Id;

        var ex = await FluentActions.Awaiting(() =>
                svc.ChangePasswordAsync(new ChangePasswordRequest("nope1234", "newpass99", "newpass99"), null))
            .Should().ThrowAsync<BusinessException>();
        ex.Which.Message.Should().Be("Mật khẩu hiện tại không đúng");
    }

    [Fact]
    public async Task ChangePassword_updates_hash_and_revokes_other_refresh_tokens()
    {
        var svc = Create();
        var current = await svc.RegisterAsync(Reg());
        var other = await svc.LoginAsync(new LoginRequest("alice_01", "abcd1234"));
        _user.UserId = current.User.Id;

        await svc.ChangePasswordAsync(new ChangePasswordRequest("abcd1234", "newpass99", "newpass99"), current.RefreshToken);

        (await svc.LoginAsync(new LoginRequest("alice_01", "newpass99"))).User.Username.Should().Be("alice_01");
        await FluentActions.Awaiting(() => svc.LoginAsync(new LoginRequest("alice_01", "abcd1234")))
            .Should().ThrowAsync<UnauthorizedException>();
        await FluentActions.Awaiting(() => svc.RefreshAsync(other.RefreshToken)).Should().ThrowAsync<UnauthorizedException>();
        (await svc.RefreshAsync(current.RefreshToken)).AccessToken.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void ChangePassword_validator_checks_strength_and_confirmation()
    {
        var v = new ChangePasswordRequestValidator();
        v.Validate(new ChangePasswordRequest("x", "abcd1234", "abcd1234")).IsValid.Should().BeTrue();
        v.Validate(new ChangePasswordRequest("x", "weak", "weak")).IsValid.Should().BeFalse();
        v.Validate(new ChangePasswordRequest("x", "abcd1234", "other1234")).IsValid.Should().BeFalse();
    }
}
