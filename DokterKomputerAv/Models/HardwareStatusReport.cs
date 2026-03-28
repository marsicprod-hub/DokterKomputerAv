namespace SystemGuardian.Models;

public sealed class HardwareStatusReport
{
    public double? CpuTemperatureCelsius { get; init; }
    public double CpuLoadPercent { get; init; }
    public double MemoryUsagePercent { get; init; }
    public long TotalPhysicalMemoryBytes { get; init; }
    public long AvailablePhysicalMemoryBytes { get; init; }
    public bool? DiskSmartHealthy { get; init; }
    public IReadOnlyList<DriveHealthInfo> Drives { get; init; } = [];
    public IReadOnlyList<DiagnosticIssue> Issues { get; init; } = [];
}
