namespace SystemGuardian.Models;

public sealed class LiveTelemetrySnapshot
{
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.Now;
    public double CpuLoadPercent { get; init; }
    public double MemoryUsagePercent { get; init; }
    public double DiskUsagePercent { get; init; }
    public string DiskLabel { get; init; } = string.Empty;
}
