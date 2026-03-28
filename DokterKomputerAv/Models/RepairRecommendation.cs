namespace SystemGuardian.Models;

public sealed class RepairRecommendation
{
    public RepairActionType ActionType { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string? Target { get; init; }
    public bool RequiresElevation { get; init; }
}
