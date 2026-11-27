using HomeTour.Domain.Rules;

namespace HomeTour.Domain.Tests;

public class PhoneNormalizerTests
{
    [Theory]
    [InlineData("0912 345 678", "+84912345678")]
    [InlineData("84912345678", "+84912345678")]
    [InlineData("912345678", "+84912345678")]
    [InlineData("+84 912 345 678", "+84912345678")]
    [InlineData("091-234-5678", "+84912345678")]
    public void Normalizes(string input, string expected) =>
        PhoneNormalizer.Normalize(input).Should().Be(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    public void Returns_null_when_no_digits(string? input) =>
        PhoneNormalizer.Normalize(input).Should().BeNull();
}
