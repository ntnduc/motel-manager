using HomeTour.Domain.Rules;

namespace HomeTour.Domain.Tests;

public class OverlapTests
{
    private static DateOnly D(int day) => new(2026, 1, day);

    [Theory]
    [InlineData(1, 10, 11, 20, false)] // adjacent, disjoint
    [InlineData(1, 10, 10, 20, true)]  // touching on one day is inclusive
    [InlineData(5, 15, 1, 6, true)]
    [InlineData(1, 31, 10, 12, true)]  // containment
    [InlineData(10, 12, 1, 31, true)]
    [InlineData(11, 20, 1, 10, false)]
    public void Closed_ranges(int aS, int aE, int bS, int bE, bool expected)
        => DateRangeRules.Overlaps(D(aS), D(aE), D(bS), D(bE)).Should().Be(expected);

    [Fact]
    public void Open_ended_a_blocks_later_b() => DateRangeRules.Overlaps(D(1), null, D(20), D(25)).Should().BeTrue();

    [Fact]
    public void Open_ended_a_does_not_block_earlier_b() => DateRangeRules.Overlaps(D(10), null, D(1), D(9)).Should().BeFalse();

    [Fact]
    public void Open_ended_b_blocks_later_a() => DateRangeRules.Overlaps(D(20), D(25), D(1), null).Should().BeTrue();

    [Fact]
    public void Open_ended_b_does_not_block_earlier_a() => DateRangeRules.Overlaps(D(1), D(9), D(10), null).Should().BeFalse();

    [Fact]
    public void Both_open_ended_always_overlap() => DateRangeRules.Overlaps(D(1), null, D(30), null).Should().BeTrue();
}
