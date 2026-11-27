using System.Text.Json;

namespace HomeTour.Application.Jobs;

/// <summary>Latest job run for the dashboard; Summary is the parsed JSON counts object.</summary>
public record JobRunDto(
    Guid Id,
    string JobName,
    DateTime StartedAt,
    DateTime? FinishedAt,
    string Status,
    JsonElement? Summary,
    string? Error);
