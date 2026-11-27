using HomeTour.Domain.Common;

namespace HomeTour.Domain.Tests;

public class MoneyTests
{
    [Theory]
    [InlineData("2.5", "3")]
    [InlineData("-2.5", "-3")]
    [InlineData("2.4", "2")]
    [InlineData("-2.4", "-2")]
    [InlineData("0.5", "1")]
    [InlineData("1000", "1000")]
    public void RoundMoney_RoundsHalfAwayFromZero(string input, string expected)
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        Money.RoundMoney(decimal.Parse(input, ci)).Should().Be(decimal.Parse(expected, ci));
    }
}
