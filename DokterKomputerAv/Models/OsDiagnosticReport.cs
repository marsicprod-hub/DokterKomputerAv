namespace SystemGuardian.Models;

public sealed class OsDiagnosticReport
{
    public bool HasPendingWindowsUpdates { get; init; }
    public bool HasPendingReboot { get; init; }
    public bool HasRegistryAnomalies { get; init; }
    public int BrokenStartupEntryCount { get; init; }
    public long TemporaryFileBytes { get; init; }
    public long WindowsTemporaryFileBytes { get; init; }
    public bool IntegrityCheckExecuted { get; init; }
    public bool DismHealthCheckExecuted { get; init; }
    public bool? ComponentStoreHealthy { get; init; }
    public IReadOnlyList<ServiceHealthSnapshot> ServiceHealth { get; init; } = [];
    public IReadOnlyList<DiagnosticIssue> Issues { get; init; } = [];
}
