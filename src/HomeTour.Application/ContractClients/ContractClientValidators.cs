using FluentValidation;
using HomeTour.Domain.Rules;

namespace HomeTour.Application.ContractClients;

public class AddContractClientRequestValidator : AbstractValidator<AddContractClientRequest>
{
    public AddContractClientRequestValidator()
    {
        RuleFor(x => x.ContractId).NotEmpty().WithMessage("Hợp đồng không tồn tại");
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Tên người thuê không được để trống");
        RuleFor(x => x.PhoneNumber).Must(p => PhoneNormalizer.Normalize(p) is not null)
            .WithMessage("Số điện thoại không hợp lệ");
    }
}

public class UpdateContractClientRequestValidator : AbstractValidator<UpdateContractClientRequest>
{
    public UpdateContractClientRequestValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Người thuê không tồn tại");
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Tên người thuê không được để trống");
    }
}
