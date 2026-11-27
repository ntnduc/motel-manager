using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Rules;

/// <summary>One line of a pre-invoice.</summary>
public sealed record PreInvoiceItem(InvoiceItemType Type, string Name, decimal Amount);

/// <summary>Pure result of the pre-invoice builder (spec 7.1); status is always DRAFT.</summary>
public sealed record PreInvoiceResult(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly DueDate,
    IReadOnlyList<PreInvoiceItem> Items,
    decimal TotalAmount);

/// <summary>Builds the first invoice of a contract (spec 7.1); "today" is always passed in.</summary>
public static class PreInvoiceBuilder
{
    public const string RoomRentName = "Tiền thuê";
    public const string DepositName = "Tiền cọc";

    /// <summary>Returns null when no invoice is needed (no items).</summary>
    public static PreInvoiceResult? Build(
        DateOnly startDate, decimal rentAmount, decimal depositAmountPaid, bool isPrepaidRoom, DateOnly today)
    {
        if (isPrepaidRoom && depositAmountPaid == 0) return null;

        var daysInMonth = DateTime.DaysInMonth(startDate.Year, startDate.Month);
        var periodEnd = new DateOnly(startDate.Year, startDate.Month, daysInMonth);
        var items = new List<PreInvoiceItem>();

        if (isPrepaidRoom)
        {
            var occupiedDays = periodEnd.DayNumber - startDate.DayNumber + 1;
            var rent = occupiedDays == daysInMonth
                ? rentAmount
                : Money.RoundMoney(rentAmount / daysInMonth * occupiedDays);
            items.Add(new(InvoiceItemType.ROOM_RENT, RoomRentName, Math.Max(0, rent)));
        }

        if (depositAmountPaid > 0)
            items.Add(new(InvoiceItemType.DEPOSIT_CONTRACT, DepositName, depositAmountPaid));

        if (items.Count == 0) return null;

        var total = Money.RoundMoney(items.Sum(i => i.Amount));
        return new(startDate, periodEnd, today.AddDays(1), items, total);
    }
}
