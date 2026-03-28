namespace SystemGuardian.Models;

public sealed class InstalledApplicationInfo
{
    public string Name { get; init; } = string.Empty;
    public string Publisher { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public string InstallLocation { get; init; } = string.Empty;
    public string Scope { get; init; } = string.Empty;
    public string RegistryKeyPath { get; init; } = string.Empty;
}
