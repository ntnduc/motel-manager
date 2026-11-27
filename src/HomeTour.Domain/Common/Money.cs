namespace HomeTour.Domain.Common;

public static class Money
{
    /// <summary>VND has no decimals: round half away from zero.</summary>
    public static decimal RoundMoney(decimal x) => Math.Round(x, 0, MidpointRounding.AwayFromZero);
}
