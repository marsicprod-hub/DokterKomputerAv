namespace SystemGuardian.Models;

public sealed class SystemGuardianSettings
{
    public int MonitoringIntervalMinutes { get; init; } = 5;
    public int LiveTelemetryIntervalSeconds { get; init; } = 15;
    public bool EnableBackgroundMonitoring { get; init; } = true;
    public bool EnableRealtimeAlerts { get; init; } = true;
    public bool EnableAggressiveRepairs { get; init; }
    public bool AllowProcessTermination { get; init; } = true;
    public bool AllowServiceRestart { get; init; } = true;
    public bool AllowTemporaryCleanup { get; init; } = true;
    public bool AllowSystemImageRepair { get; init; } = true;
    public double CpuAlertThresholdPercent { get; init; } = 90;
    public double MemoryAlertThresholdPercent { get; init; } = 90;
    public double DiskAlertThresholdPercent { get; init; } = 95;
    public int AlertCooldownSeconds { get; init; } = 300;
    public IReadOnlyList<string> ProcessExclusions { get; init; } = [];
    public IReadOnlyList<string> PathExclusions { get; init; } = [];
}
