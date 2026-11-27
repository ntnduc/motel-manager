using FluentValidation;

namespace HomeTour.Application.ContractServices;

public class UpdateContractServiceRequestValidator : AbstractValidator<UpdateContractServiceRequest>
{
    public UpdateContractServiceRequestValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Dịch vụ hợp đồng không tồn tại");
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên dịch vụ không được để trống");
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).WithMessage("Giá dịch vụ không hợp lệ");
    }
}

public class UpdateContractServicePriceRequestValidator : AbstractValidator<UpdateContractServicePriceRequest>
{
    public UpdateContractServicePriceRequestValidator()
    {
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).WithMessage("Giá dịch vụ không hợp lệ");
    }
}
