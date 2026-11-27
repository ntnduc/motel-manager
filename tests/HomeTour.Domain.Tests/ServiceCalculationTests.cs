using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;

namespace HomeTour.Domain.Tests;

public class ServiceCalculationTests
{
    [Fact]
    public void Fixed_per_room_is_price()
    {
        var r = ServiceAmountCalculator.Calculate(ServiceCalculationMethod.FIXED_PER_ROOM, 100_000m, 5m, null);
        r.Amount.Should().Be(100_000m);
        r.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(ServiceCalculationMethod.FIXED_PER_PERSON)]
    [InlineData(ServiceCalculationMethod.FIXED_PER_NUMBER)]
    public void Fixed_per_person_and_number_multiply_price(ServiceCalculationMethod method)
    {
        ServiceAmountCalculator.Calculate(method, 50_000m, 3m, null).Amount.Should().Be(150_000m);
    }

    [Fact]
    public void Per_unit_simple_uses_reading_difference()
    {
        var r = ServiceAmountCalculator.Calculate(ServiceCalculationMethod.PER_UNIT_SIMPLE, 3_500m, 150m, 100m);
        r.Amount.Should().Be(175_000m);
        r.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Per_unit_simple_equal_readings_is_zero()
    {
        var r = ServiceAmountCalculator.Calculate(ServiceCalculationMethod.PER_UNIT_SIMPLE, 3_500m, 100m, 100m);
        r.Amount.Should().Be(0m);
        r.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Per_unit_simple_new_below_old_is_error()
    {
        var r = ServiceAmountCalculator.Calculate(ServiceCalculationMethod.PER_UNIT_SIMPLE, 3_500m, 90m, 100m);
        r.IsValid.Should().BeFalse();
        r.Error.Should().Be("Chỉ số mới phải lớn hơn hoặc bằng chỉ số cũ");
    }

    [Fact]
    public void Free_is_zero()
    {
        ServiceAmountCalculator.Calculate(ServiceCalculationMethod.FREE, 99_000m, 4m, null).Amount.Should().Be(0m);
    }

    [Fact]
    public void Amount_is_rounded_to_whole_dong()
    {
        ServiceAmountCalculator.Calculate(ServiceCalculationMethod.FIXED_PER_NUMBER, 1_000.5m, 1m, null)
            .Amount.Should().Be(1_001m);
    }
}
