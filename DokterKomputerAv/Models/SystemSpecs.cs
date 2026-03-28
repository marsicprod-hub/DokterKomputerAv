namespace SystemGuardian.Models;

public sealed class SystemSpecs
{
    public string DeviceName { get; init; } = Environment.MachineName;
    public string CpuName { get; init; } = "Unavailable";
    public string TotalMemory { get; init; } = "Unavailable";
    public string OperatingSystem { get; init; } = Environment.OSVersion.VersionString;
}
