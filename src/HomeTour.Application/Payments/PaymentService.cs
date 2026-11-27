using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Application.Common.Paging;
using HomeTour.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Payments;

public class PaymentService(IAppDbContext db, IPropertyAccessGuard guard) : IPaymentService
{
    public const string UpdateMessage =
        "Payment đã tạo không thể chỉnh sửa. Vui lòng tạo một bút toán điều chỉnh khác nếu cần.";
    public const string DeleteMessage = "Payment đã tạo không thể xóa.";

    private static readonly FilterMap<Payment> Filters = new()
    {
        ["invoiceId"] = (q, v) => FilterParse.Guid(v, out var id) ? q.Where(x => x.InvoiceId == id) : q,
        ["propertyId"] = (q, v) => FilterParse.Guid(v, out var id) ? q.Where(x => x.PropertyId == id) : q,
    };

    private static readonly SortMap<Payment> Sorts = new()
    {
        ["paymentDate"] = x => x.PaymentDate,
        ["amount"] = x => x.Amount,
        ["createdAt"] = x => x.CreatedAt,
    };

    private static PaymentDto ToDto(Payment p) =>
        new(p.Id, p.InvoiceId, p.PropertyId, p.PaymentDate, p.Amount, p.Type, p.PaymentMethod, p.Notes, p.CreatedAt);

    public async Task<PagedResult<PaymentDto>> ListAsync(PagedQuery query, CancellationToken ct = default)
    {
        // An explicit foreign propertyId filter is a 403, not an empty page.
        if (query.Filters.TryGetValue("propertyId", out var pid) && Guid.TryParse(pid, out var propertyId))
            await guard.EnsurePropertyAccessAsync(propertyId, ct);

        var page = await db.Payments.AsNoTracking().ToPagedResultAsync(
            query, Filters, Sorts,
            q => q.OrderByDescending(x => x.PaymentDate).ThenByDescending(x => x.CreatedAt),
            null, ct);
        return new PagedResult<PaymentDto>(page.Items.Select(ToDto).ToList(), page.Total, page.Limit, page.Offset);
    }

    public async Task<IReadOnlyList<PaymentDto>> GetByInvoiceAsync(Guid invoiceId, CancellationToken ct = default)
    {
        var invoice = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == invoiceId, ct)
            ?? throw new NotFoundException("Hóa đơn không tồn tại");
        await guard.EnsurePropertyAccessAsync(invoice.PropertyId, ct);

        var list = await db.Payments.AsNoTracking().Where(p => p.InvoiceId == invoiceId)
            .OrderBy(p => p.PaymentDate).ThenBy(p => p.CreatedAt).ToListAsync(ct);
        return list.Select(ToDto).ToList();
    }

    public Task<PaymentDto> UpdateAsync(Guid id, CancellationToken ct = default) =>
        Task.FromException<PaymentDto>(new BusinessException(UpdateMessage));

    public Task DeleteAsync(Guid id, CancellationToken ct = default) =>
        Task.FromException(new BusinessException(DeleteMessage));
}
