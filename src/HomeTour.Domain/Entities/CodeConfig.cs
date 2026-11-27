using HomeTour.Domain.Common;
using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Entities;

public class CodeConfig : BaseEntity
{
    /// <summary>CONTRACT or INVOICE.</summary>
    public string Code { get; set; } = null!;
    /// <summary>Null = default config.</summary>
    public Guid? PropertyId { get; set; }
    public string Prefix { get; set; } = string.Empty;
    public string Suffix { get; set; } = string.Empty;
    public string Format { get; set; } = "{prefix}{date}{counter}{suffix}";
    public string FormatDatePattern { get; set; } = "MMyy";
    public int Length { get; set; }
    public CodeResetType ResetType { get; set; } = CodeResetType.NONE;

    public Property? Property { get; set; }
}
