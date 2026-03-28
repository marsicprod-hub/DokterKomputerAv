namespace SystemGuardian.Models;

public sealed class ApplicationHealthReport
{
    public int InstalledApplicationCount { get; init; }
    public int RunningProcessCount { get; init; }
    public int UnresponsiveProcessCount { get; init; }
    public int OrphanedProcessCount { get; init; }
    public int CrashDumpCount { get; init; }
    public IReadOnlyList<ApplicationResourceEntry> TopProcesses { get; init; } = [];
    public IReadOnlyList<InstalledApplicationInfo> InstalledApplications { get; init; } = [];
    public IReadOnlyList<CacheCandidate> CacheCandidates { get; init; } = [];
    public IReadOnlyList<DiagnosticIssue> Issues { get; init; } = [];
}
