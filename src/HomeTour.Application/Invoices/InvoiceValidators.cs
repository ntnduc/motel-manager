using FluentValidation;

namespace HomeTour.Application.Invoices;

public class CancelInvoiceRequestValidator : AbstractValidator<CancelInvoiceRequest>
{
    public CancelInvoiceRequestValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Hóa đơn không tồn tại");
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Vui lòng nhập lý do hủy hóa đơn");
    }
}

public class CreateInvoiceRequestValidator : AbstractValidator<CreateInvoiceRequest>
{
    public CreateInvoiceRequestValidator()
    {
        RuleFor(x => x.ContractId).NotEmpty().WithMessage("Hợp đồng không tồn tại");
        RuleFor(x => x.RoomId).NotEmpty().WithMessage("Phòng không được để trống");
        RuleFor(x => x.PropertyId).NotEmpty().WithMessage("Tài sản không được để trống");
        RuleFor(x => x.BillingPeriodEnd).GreaterThanOrEqualTo(x => x.BillingPeriodStart)
            .WithMessage("Ngày kết thúc kỳ phải lớn hơn hoặc bằng ngày bắt đầu kỳ");
        RuleFor(x => x.InvoiceItems).NotNull().WithMessage("Hóa đơn phải có ít nhất 1 khoản mục");
        RuleForEach(x => x.InvoiceItems).ChildRules(i =>
        {
            i.RuleFor(v => v.Name).NotEmpty().WithMessage("Tên khoản mục không được để trống");
            i.RuleFor(v => v.Amount).GreaterThanOrEqualTo(0).WithMessage("Số tiền khoản mục không hợp lệ");
        }).When(x => x.InvoiceItems is not null);
    }
}
