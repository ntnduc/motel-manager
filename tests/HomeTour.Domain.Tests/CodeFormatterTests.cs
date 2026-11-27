using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;

namespace HomeTour.Domain.Tests;

public class CodeFormatterTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    [Fact]
    public void Formats_contract_code() =>
        CodeFormatter.Format("{prefix}{date}{counter}{suffix}", "HD", "", "MMyy", D(2026, 11, 27), 1, 4)
            .Should().Be("HD11260001");

    [Fact]
    public void Formats_with_suffix_and_default_date_pattern() =>
        CodeFormatter.Format("{prefix}{date}{counter}{suffix}", "A", "Z", null, D(2026, 3, 1), 12, 3)
            .Should().Be("A0326012Z");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void No_format_returns_plain_counter(string? format) =>
        CodeFormatter.Format(format, "HD", "X", "MMyy", D(2026, 11, 27), 7, 4).Should().Be("0007");

    [Fact]
    public void Counter_longer_than_length_is_not_truncated() =>
        CodeFormatter.PadCounter(12345, 4).Should().Be("12345");

    [Fact]
    public void None_never_resets() =>
        CodeFormatter.ShouldReset(CodeResetType.NONE, D(2020, 1, 1), D(2026, 11, 27)).Should().BeFalse();

    [Fact]
    public void Missing_last_reset_resets() =>
        CodeFormatter.ShouldReset(CodeResetType.MONTHLY, null, D(2026, 11, 27)).Should().BeTrue();

    [Theory]
    [InlineData(2026, 11, 1, 2026, 11, 30, false)]
    [InlineData(2026, 10, 31, 2026, 11, 1, true)]
    [InlineData(2025, 11, 15, 2026, 11, 15, true)]
    public void Monthly(int ly, int lm, int ld, int ty, int tm, int td, bool expected) =>
        CodeFormatter.ShouldReset(CodeResetType.MONTHLY, D(ly, lm, ld), D(ty, tm, td)).Should().Be(expected);

    [Theory]
    [InlineData(2026, 1, 1, 2026, 12, 31, false)]
    [InlineData(2025, 12, 31, 2026, 1, 1, true)]
    public void Yearly(int ly, int lm, int ld, int ty, int tm, int td, bool expected) =>
        CodeFormatter.ShouldReset(CodeResetType.YEARLY, D(ly, lm, ld), D(ty, tm, td)).Should().Be(expected);

    [Theory]
    [InlineData(2026, 11, 23, 2026, 11, 29, false)] // Mon..Sun same ISO week
    [InlineData(2026, 11, 29, 2026, 11, 30, true)]  // Sun -> Mon
    [InlineData(2025, 12, 29, 2026, 1, 2, false)]   // ISO week 1 of 2026 spans the year boundary
    [InlineData(2026, 1, 2, 2027, 1, 1, true)]
    public void Weekly_iso(int ly, int lm, int ld, int ty, int tm, int td, bool expected) =>
        CodeFormatter.ShouldReset(CodeResetType.WEEKLY, D(ly, lm, ld), D(ty, tm, td)).Should().Be(expected);
}
