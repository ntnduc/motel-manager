using FluentValidation;

namespace HomeTour.Application.Rooms;

public class RoomRequestValidator : AbstractValidator<RoomRequest>
{
    public RoomRequestValidator()
    {
        RuleFor(x => x.PropertyId).NotNull().WithMessage("Tài sản không được để trống")
            .When(x => x.Id is null);
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên phòng không được để trống")
            .MaximumLength(200).WithMessage("Tên phòng tối đa 200 ký tự");
        RuleFor(x => x.RentAmount).GreaterThanOrEqualTo(0).WithMessage("Giá thuê không hợp lệ");
        RuleFor(x => x.DefaultDepositAmount).GreaterThanOrEqualTo(0).WithMessage("Tiền cọc mặc định không hợp lệ");
        RuleFor(x => x.Area).GreaterThan(0).When(x => x.Area.HasValue).WithMessage("Diện tích không hợp lệ");
        RuleFor(x => x.MaxOccupancy).GreaterThan(0).When(x => x.MaxOccupancy.HasValue)
            .WithMessage("Số người tối đa không hợp lệ");
        RuleFor(x => x.Floor).GreaterThan(0).When(x => x.Floor.HasValue).WithMessage("Tầng không hợp lệ");
        RuleFor(x => x.DefaultPaymentDueDay).InclusiveBetween(1, 31).When(x => x.DefaultPaymentDueDay.HasValue)
            .WithMessage("Ngày thanh toán không hợp lệ!");
    }
}
