using FluentValidation;
using HomeTour.Domain.Rules;

namespace HomeTour.Application.Contracts;

public class ContractClientInputValidator : AbstractValidator<ContractClientInput>
{
    public ContractClientInputValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Tên người thuê không được để trống");
        RuleFor(x => x.PhoneNumber).Must(p => PhoneNormalizer.Normalize(p) is not null)
            .WithMessage("Số điện thoại không hợp lệ");
    }
}

public class ContractServiceInputValidator : AbstractValidator<ContractServiceInput>
{
    public ContractServiceInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên dịch vụ không được để trống");
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).WithMessage("Giá dịch vụ không hợp lệ");
    }
}

public class CancelPreInvoiceRequestValidator : AbstractValidator<CancelPreInvoiceRequest>
{
    public CancelPreInvoiceRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Vui lòng nhập lý do hủy hóa đơn");
    }
}

public class DeactivateContractRequestValidator: AbstractValidator<DeactivateContractRequest>
{
    public DeactivateContractRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Lý do hủy hợp đồng không được để trống");
        RuleFor(x => x.Status)
            .Must(s => s is null or Domain.Enums.ContractStatus.TERMINATED_EARLY or Domain.Enums.ContractStatus.ENDED)
            .WithMessage("Trạng thái hợp đồng không hợp lệ");
    }
}

public class CreateContractRequestValidator : AbstractValidator<CreateContractRequest>
{
    public CreateContractRequestValidator()
    {
        RuleFor(x => x.PropertyId).NotEmpty().WithMessage("Tài sản không được để trống");
        RuleFor(x => x.RoomId).NotEmpty().WithMessage("Phòng không được để trống");
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).When(x => x.EndDate.HasValue)
            .WithMessage("Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu");
        RuleFor(x => x.RentAmountAgreed).GreaterThanOrEqualTo(0).WithMessage("Giá thuê không hợp lệ");
        RuleFor(x => x.DepositAmountPaid).GreaterThanOrEqualTo(0).When(x => x.DepositAmountPaid.HasValue)
            .WithMessage("Tiền cọc không hợp lệ");
        RuleFor(x => x.PartnerClientCount).GreaterThanOrEqualTo(0).When(x => x.PartnerClientCount.HasValue)
            .WithMessage("Số người thuê không hợp lệ");
        RuleFor(x => x.PaymentDueDay).InclusiveBetween(1, 31).WithMessage("Ngày thanh toán không hợp lệ!");
        RuleForEach(x => x.ContractClient).SetValidator(new ContractClientInputValidator());
        RuleForEach(x => x.ContractServices).SetValidator(new ContractServiceInputValidator());
    }
}

public class UpdateContractRequestValidator : AbstractValidator<UpdateContractRequest>
{
    public UpdateContractRequestValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Hợp đồng không tồn tại");
        RuleFor(x => x.RentAmountAgreed).GreaterThanOrEqualTo(0).When(x => x.RentAmountAgreed.HasValue)
            .WithMessage("Giá thuê không hợp lệ");
        RuleFor(x => x.DepositAmountPaid).GreaterThanOrEqualTo(0).When(x => x.DepositAmountPaid.HasValue)
            .WithMessage("Tiền cọc không hợp lệ");
        RuleFor(x => x.PaymentDueDay).InclusiveBetween(1, 31).When(x => x.PaymentDueDay.HasValue)
            .WithMessage("Ngày thanh toán không hợp lệ!");
    }
}
