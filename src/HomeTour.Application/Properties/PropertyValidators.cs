using FluentValidation;

namespace HomeTour.Application.Properties;

public class PropertyServiceItemValidator : AbstractValidator<PropertyServiceItem>
{
    public PropertyServiceItemValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên dịch vụ không được để trống");
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).WithMessage("Giá dịch vụ không hợp lệ");
    }
}

public class PropertyRequestValidator : AbstractValidator<PropertyRequest>
{
    public PropertyRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên tài sản không được để trống")
            .MaximumLength(200).WithMessage("Tên tài sản tối đa 200 ký tự");
        RuleFor(x => x.Address).NotEmpty().WithMessage("Địa chỉ không được để trống");
        RuleFor(x => x.DefaultRoomRent).GreaterThanOrEqualTo(0).WithMessage("Giá thuê mặc định không hợp lệ");
        RuleFor(x => x.TotalRoom).GreaterThanOrEqualTo(0).WithMessage("Tổng số phòng không hợp lệ");
        RuleFor(x => x.NumberFloor).GreaterThan(0).When(x => x.NumberFloor.HasValue)
            .WithMessage("Số tầng không hợp lệ");

        RuleFor(x => x.PaymentDate)
            .Must(v => v!.Value == decimal.Truncate(v.Value)).WithMessage("Ngày thanh toán phải là số nguyên!")
            .Must(v => v!.Value is >= 1 and <= 31).WithMessage("Ngày thanh toán không hợp lệ!")
            .When(x => x.PaymentDate.HasValue);

        RuleForEach(x => x.Services).SetValidator(new PropertyServiceItemValidator());
    }
}
