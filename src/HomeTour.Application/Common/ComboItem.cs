using System.Text.Json.Serialization;

namespace HomeTour.Application.Common;

/// <summary>Dropdown item: { label, value, extra? }.</summary>
public sealed record ComboItem(
    string Label,
    string Value,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? Extra = null);
