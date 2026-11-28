namespace HomeTour.Application.Files;

/// <summary>Per-category upload limits (spec section 10, Files).</summary>
public static class FileCategories
{
    public const string Avatar = "avatar";
    public const string Contract = "contract";
    public const string Property = "property";
    public const string Room = "room";

    public const int MaxFilesPerRequest = 10;
    public const long DefaultMaxBytes = 10 * 1024 * 1024;

    public sealed record Rule(long MaxBytes, IReadOnlyList<string> Extensions, bool PublicByDefault);

    private static readonly string[] Images = ["jpg", "jpeg", "png", "webp"];

    private static readonly Dictionary<string, Rule> Rules = new(StringComparer.OrdinalIgnoreCase)
    {
        [Avatar] = new(5 * 1024 * 1024, Images, true),
        [Contract] = new(20 * 1024 * 1024, ["pdf", "jpg", "jpeg", "png"], false),
        [Property] = new(DefaultMaxBytes, Images, true),
        [Room] = new(DefaultMaxBytes, Images, true),
    };

    // The declared mime type must match the extension.
    private static readonly Dictionary<string, string> MimeByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        ["jpg"] = "image/jpeg",
        ["jpeg"] = "image/jpeg",
        ["png"] = "image/png",
        ["webp"] = "image/webp",
        ["pdf"] = "application/pdf",
    };

    public static Rule? Find(string? category) =>
        category is not null && Rules.TryGetValue(category.Trim(), out var rule) ? rule : null;

    /// <summary>Lower-case extension without the dot ("" when none).</summary>
    public static string ExtensionOf(string fileName) =>
        Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();

    /// <summary>Returns the Vietnamese error message, or null when the file is acceptable for the rule.</summary>
    public static string? Validate(Rule rule, string fileName, string contentType, long length)
    {
        if (length <= 0) return "Tệp tải lên rỗng";
        if (length > rule.MaxBytes) return $"Kích thước tệp tối đa {rule.MaxBytes / (1024 * 1024)}MB";

        var ext = ExtensionOf(fileName);
        if (!rule.Extensions.Contains(ext)
            || !MimeByExtension.TryGetValue(ext, out var mime)
            || !string.Equals(mime, contentType?.Split(';')[0].Trim(), StringComparison.OrdinalIgnoreCase))
            return $"Định dạng tệp không hợp lệ (chỉ chấp nhận {string.Join(", ", rule.Extensions)})";
        return null;
    }
}
