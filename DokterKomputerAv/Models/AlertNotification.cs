namespace SystemGuardian.Models;

public sealed class AlertNotification
{
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.Now;
    public string Key { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public DiagnosticSeverity Severity { get; init; }
}
