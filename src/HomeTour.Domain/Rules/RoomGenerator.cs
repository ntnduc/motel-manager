using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Rules;

/// <summary>Pure generator of the default rooms created together with a property.</summary>
public static class RoomGenerator
{
    public const int DefaultPaymentDueDay = 5;

    /// <summary>
    /// Builds <paramref name="totalRoom"/> rooms named "Phòng 1..N" (continuous numbering).
    /// With floors, rooms are split evenly and the first <c>totalRoom % numberFloor</c> floors get one extra room;
    /// without floors (null or &lt;= 0) the floor is null. PropertyId is left for the caller to set.
    /// </summary>
    public static List<Room> Generate(int totalRoom, int? numberFloor, decimal defaultRoomRent, int? paymentDate)
    {
        var rooms = new List<Room>();
        if (totalRoom <= 0) return rooms;

        var dueDay = paymentDate ?? DefaultPaymentDueDay;
        var number = 1;

        if (numberFloor is > 0)
        {
            var floors = numberFloor.Value;
            var baseCount = totalRoom / floors;
            var remainder = totalRoom % floors;
            for (var floor = 1; floor <= floors; floor++)
            {
                var count = baseCount + (floor <= remainder ? 1 : 0);
                for (var i = 0; i < count; i++)
                    rooms.Add(Build(number++, floor, defaultRoomRent, dueDay));
            }
        }
        else
        {
            for (var i = 0; i < totalRoom; i++)
                rooms.Add(Build(number++, null, defaultRoomRent, dueDay));
        }

        return rooms;
    }

    private static Room Build(int number, int? floor, decimal rent, int dueDay) => new()
    {
        Name = $"Phòng {number}",
        Floor = floor,
        Status = RoomStatus.AVAILABLE,
        RentAmount = rent,
        DefaultDepositAmount = rent,
        DefaultPaymentDueDay = dueDay,
    };
}
