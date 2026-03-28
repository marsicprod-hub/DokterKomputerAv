namespace SystemGuardian.Models;

public sealed class RepairResult
{
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public RepairActionType ActionType { get; init; }
    public string? Target { get; init; }
    public bool Success { get; init; }
    public string? Output { get; init; }
    public string Message { get; init; } = string.Empty;
}
