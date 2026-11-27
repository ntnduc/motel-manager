using FluentValidation;

namespace HomeTour.Application.Auth;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Username)
            .NotEmpty().WithMessage("Tên đăng nhập không được để trống")
            .Must(IsValidUsername).When(x => !string.IsNullOrEmpty(x.Username))
            .WithMessage("Tên đăng nhập không hợp lệ");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Mật khẩu tối thiểu 8 ký tự, gồm chữ và số")
            .Must(IsValidPassword).When(x => !string.IsNullOrEmpty(x.Password))
            .WithMessage("Mật khẩu tối thiểu 8 ký tự, gồm chữ và số");

        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.Password).WithMessage("Mật khẩu xác nhận không khớp");

        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Họ tên không được để trống")
            .MaximumLength(200).WithMessage("Họ tên tối đa 200 ký tự");

        RuleFor(x => x.Email)
            .EmailAddress().WithMessage("Email không hợp lệ")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
    }

    // 4-50 chars of letters, digits, '.', '_' or '-' (brief section 3, User).
    private static bool IsValidUsername(string username) =>
        username.Length is >= 4 and <= 50
        && username.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-');

    internal static bool IsValidPassword(string password) =>
        password.Length >= 8 && password.Any(char.IsLetter) && password.Any(char.IsDigit);
}

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Username).NotEmpty().WithMessage("Tên đăng nhập không được để trống");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Mật khẩu không được để trống");
    }
}

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().WithMessage("Mật khẩu hiện tại không được để trống");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("Mật khẩu tối thiểu 8 ký tự, gồm chữ và số")
            .Must(RegisterRequestValidator.IsValidPassword).When(x => !string.IsNullOrEmpty(x.NewPassword))
            .WithMessage("Mật khẩu tối thiểu 8 ký tự, gồm chữ và số");

        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.NewPassword).WithMessage("Mật khẩu xác nhận không khớp");
    }
}
