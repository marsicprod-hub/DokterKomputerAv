namespace SystemGuardian.Models;

public sealed class DiagnosticLogEntry
{
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public string Category { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public string Details { get; init; } = string.Empty;
    public string Outcome { get; init; } = string.Empty;
}
