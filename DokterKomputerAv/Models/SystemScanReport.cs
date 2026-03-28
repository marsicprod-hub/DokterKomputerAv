namespace SystemGuardian.Models;

public sealed class SystemScanReport
{
    public SystemSpecs Specs { get; init; } = new();
    public int HealthScore { get; init; }
    public int CriticalIssueCount { get; init; }
    public int WarningIssueCount { get; init; }
    public HardwareStatusReport Hardware { get; init; } = new();
    public OsDiagnosticReport OperatingSystem { get; init; } = new();
    public ApplicationHealthReport Applications { get; init; } = new();
    public IReadOnlyList<DiagnosticIssue> Issues { get; init; } = [];
    public IReadOnlyList<RepairRecommendation> RecommendedRepairs { get; init; } = [];
}
