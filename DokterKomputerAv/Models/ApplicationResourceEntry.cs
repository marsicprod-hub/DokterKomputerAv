namespace SystemGuardian.Models;

public sealed class ApplicationResourceEntry
{
    public int ProcessId { get; init; }
    public string ProcessName { get; init; } = string.Empty;
    public double CpuPercent { get; init; }
    public double MemoryMegabytes { get; init; }
    public bool IsResponding { get; init; }
    public bool IsOrphaned { get; init; }
    public string? ExecutablePath { get; init; }
    public string? StartTimeText { get; init; }
    public string? CachePath { get; init; }
}
