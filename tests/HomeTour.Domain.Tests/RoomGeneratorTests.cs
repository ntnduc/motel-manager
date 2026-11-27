using HomeTour.Domain.Enums;
using HomeTour.Domain.Rules;

namespace HomeTour.Domain.Tests;

public class RoomGeneratorTests
{
    [Fact]
    public void Ten_rooms_three_floors_split_4_3_3()
    {
        var rooms = RoomGenerator.Generate(10, 3, 1_000_000m, null);

        rooms.Select(r => r.Name).Should().Equal(Enumerable.Range(1, 10).Select(i => $"Phòng {i}"));
        rooms.GroupBy(r => r.Floor).OrderBy(g => g.Key).Select(g => g.Count()).Should().Equal(4, 3, 3);
        rooms.Select(r => r.Floor).Should().Equal(1, 1, 1, 1, 2, 2, 2, 3, 3, 3);
    }

    [Fact]
    public void No_floors_gives_null_floor()
    {
        var rooms = RoomGenerator.Generate(5, null, 0m, null);

        rooms.Select(r => r.Name).Should().Equal("Phòng 1", "Phòng 2", "Phòng 3", "Phòng 4", "Phòng 5");
        rooms.Should().OnlyContain(r => r.Floor == null);
    }

    [Fact]
    public void Zero_floors_treated_as_no_floors()
    {
        var rooms = RoomGenerator.Generate(3, 0, 0m, null);
        rooms.Should().HaveCount(3).And.OnlyContain(r => r.Floor == null);
    }

    [Fact]
    public void Defaults_applied()
    {
        var rooms = RoomGenerator.Generate(2, null, 2_500_000m, null);

        rooms.Should().OnlyContain(r =>
            r.Status == RoomStatus.AVAILABLE &&
            r.RentAmount == 2_500_000m &&
            r.DefaultDepositAmount == 2_500_000m &&
            r.DefaultPaymentDueDay == 5);
    }

    [Fact]
    public void Payment_date_overrides_due_day()
    {
        RoomGenerator.Generate(2, 1, 1m, 17).Should().OnlyContain(r => r.DefaultPaymentDueDay == 17);
    }

    [Fact]
    public void Evenly_divisible_has_no_extra_rooms()
    {
        var rooms = RoomGenerator.Generate(6, 3, 1m, null);
        rooms.GroupBy(r => r.Floor).Select(g => g.Count()).Should().Equal(2, 2, 2);
    }

    [Fact]
    public void More_floors_than_rooms_fills_first_floors_only()
    {
        var rooms = RoomGenerator.Generate(2, 5, 1m, null);
        rooms.Select(r => r.Floor).Should().Equal(1, 2);
    }

    [Fact]
    public void Single_floor_holds_all_rooms()
    {
        var rooms = RoomGenerator.Generate(4, 1, 1m, null);
        rooms.Should().HaveCount(4).And.OnlyContain(r => r.Floor == 1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Non_positive_total_returns_empty(int total)
    {
        RoomGenerator.Generate(total, 3, 1m, null).Should().BeEmpty();
        RoomGenerator.Generate(total, null, 1m, null).Should().BeEmpty();
    }
}
