namespace HomeTour.Domain.Rules;

/// <summary>Normalizes Vietnamese phone numbers to E.164-like "+84..." form.</summary>
public static class PhoneNormalizer
{
    /// <summary>
    /// Returns the normalized number, or null when the input is null, blank or has no digits.
    /// Non-digits (including a leading '+') are stripped first; then "0xxx" -> "+84xxx",
    /// "84xxx" -> "+84xxx", anything else gets the "+84" prefix.
    /// </summary>
    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 0) return null;

        if (digits.StartsWith('0')) return "+84" + digits[1..];
        if (digits.StartsWith("84")) return "+" + digits;
        return "+84" + digits;
    }
}
