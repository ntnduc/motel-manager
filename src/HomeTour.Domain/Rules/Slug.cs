using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HomeTour.Domain.Rules;

/// <summary>Builds ASCII, lowercase, dash-separated slugs from Vietnamese text.</summary>
public static partial class Slug
{
    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlnum();

    public static string From(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;

        // Handle d-stroke first: it does not decompose under NFD.
        var lower = input.Trim().ToLowerInvariant().Replace('đ', 'd');
        var sb = new StringBuilder(lower.Length);
        foreach (var c in lower.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);

        return NonAlnum().Replace(sb.ToString(), "-").Trim('-');
    }
}
