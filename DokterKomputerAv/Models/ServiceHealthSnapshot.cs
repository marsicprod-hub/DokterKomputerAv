namespace SystemGuardian.Models;

public sealed class ServiceHealthSnapshot
{
    public string ServiceName { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public bool IsHealthy { get; init; }
    public string RecommendedRepairTarget { get; init; } = string.Empty;
}
