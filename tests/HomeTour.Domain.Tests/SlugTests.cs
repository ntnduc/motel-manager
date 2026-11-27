using HomeTour.Domain.Rules;

namespace HomeTour.Domain.Tests;

public class SlugTests
{
    [Theory]
    [InlineData("Điện Nước", "dien-nuoc")]
    [InlineData("Gửi xe", "gui-xe")]
    [InlineData("Internet", "internet")]
    [InlineData("  Rác  ", "rac")]
    [InlineData("Đèn  -- LED!", "den-led")]
    public void Builds_slug(string input, string expected) =>
        Slug.From(input).Should().Be(expected);
}
