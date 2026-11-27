using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Rules;

/// <summary>Result of a service line calculation; <see cref="Error"/> is a Vietnamese message when the input is invalid.</summary>
public readonly record struct ServiceAmountResult(decimal Amount, string? Error)
{
    public bool IsValid => Error is null;
}

/// <summary>Service line amount per calculation method (spec 5.4).</summary>
public static class ServiceAmountCalculator
{
    public const string MeterReadingError = "Chỉ số mới phải lớn hơn hoặc bằng chỉ số cũ";

    /// <summary>
    /// helperValue is people count / quantity / new meter reading depending on the method;
    /// oldReading is only used by PER_UNIT_SIMPLE. Missing helperValue counts as 0.
    /// </summary>
    public static ServiceAmountResult Calculate(
        ServiceCalculationMethod method, decimal price, decimal? helperValue, decimal? oldReading)
    {
        var helper = helperValue ?? 0m;
        switch (method)
        {
            case ServiceCalculationMethod.FIXED_PER_ROOM:
                return new(Money.RoundMoney(price), null);
            case ServiceCalculationMethod.FIXED_PER_PERSON:
            case ServiceCalculationMethod.FIXED_PER_NUMBER:
                return new(Money.RoundMoney(price * helper), null);
            case ServiceCalculationMethod.PER_UNIT_SIMPLE:
                var old = oldReading ?? 0m;
                if (helper < old) return new(0m, MeterReadingError);
                return new(Money.RoundMoney(price * (helper - old)), null);
            case ServiceCalculationMethod.FREE:
                return new(0m, null);
            default:
                // PER_UNIT_TIERED is not defined in spec 5.4.
                throw new NotSupportedException($"Phương thức tính {method} chưa được hỗ trợ");
        }
    }
}
