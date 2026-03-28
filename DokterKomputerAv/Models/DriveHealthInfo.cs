namespace SystemGuardian.Models;

public sealed class DriveHealthInfo
{
    public string DeviceId { get; init; } = string.Empty;
    public string Model { get; init; } = string.Empty;
    public string InterfaceType { get; init; } = string.Empty;
    public long? SizeBytes { get; init; }
    public long? FreeBytes { get; init; }
    public bool? SmartHealthy { get; init; }
    public string HealthSummary { get; init; } = string.Empty;
}
