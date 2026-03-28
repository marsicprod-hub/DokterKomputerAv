namespace SystemGuardian.Models;

public sealed class DiagnosticIssue
{
    public string Source { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public DiagnosticSeverity Severity { get; init; }
    public RepairActionType? RecommendedAction { get; init; }
    public string? Target { get; init; }
}
