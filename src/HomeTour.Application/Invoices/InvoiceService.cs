using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Invoices;

public class InvoiceService(IAppDbContext db, IPropertyAccessGuard guard, IClock clock) : IInvoiceService
{
    public async Task<InvoiceDraftDto> GetDraftForContractAsync(Guid contractId, CancellationToken ct = default)
    {
        var contract = await db.Contracts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == contractId, ct)
            ?? throw new NotFoundException("Hợp đồng không tồn tại");
        await guard.EnsurePropertyAccessAsync(contract.PropertyId, ct);

        var today = clock.Today;
        var items = new List<InvoiceItemDto>
        {
            new(null, "Tiền phòng", Money.RoundMoney(contract.RentAmountAgreed), InvoiceItemType.ROOM_RENT,
                null, null, null, null, null),
        };

        var services = await db.ContractServices.AsNoTracking()
            .Where(x => x.ContractId == contractId && x.IsEnabled)
            .OrderBy(x => x.Name).ToListAsync(ct);
        foreach (var s in services)
        {
            // For meters HelperValue is the last reading: prefill both old and new so the amount starts at 0.
            var isMeter = s.CalculationMethod == ServiceCalculationMethod.PER_UNIT_SIMPLE;
            decimal? oldReading = isMeter ? s.HelperValue ?? 0m : null;
            var helper = isMeter ? oldReading : s.HelperValue;
            var amount = ServiceAmountCalculator.Calculate(s.CalculationMethod, s.Price, helper, oldReading);
            items.Add(new(null, s.Name, amount.IsValid ? amount.Amount : 0m, InvoiceItemType.SERVICE_FEE,
                s.Id, s.CalculationMethod, s.Price, helper, oldReading));
        }

        return new InvoiceDraftDto(
            contract.Id, contract.RoomId, contract.PropertyId,
            today, today.AddMonths(1), ResolveDueDate(today, contract.PaymentDueDay),
            Money.RoundMoney(items.Sum(i => i.Amount)), items);
    }

    /// <summary>This month's due day clamped to the month length, never before today.</summary>
    public static DateOnly ResolveDueDate(DateOnly today, int paymentDueDay)
    {
        var day = Math.Clamp(paymentDueDay, 1, DateTime.DaysInMonth(today.Year, today.Month));
        var due = new DateOnly(today.Year, today.Month, day);
        return due < today ? today : due;
    }
}
