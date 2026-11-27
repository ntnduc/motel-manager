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

    private AuthService Create() => new(
        _db,
        new JwtTokenService(Options.Create(new JwtOptions { Secret = new string('k', 40) }), _clock),
        new PasswordHasherAdapter(),
        _clock);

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
}
