namespace SystemGuardian.Models;

public sealed class CacheCandidate
{
    public string ApplicationName { get; init; } = string.Empty;
    public string CachePath { get; init; } = string.Empty;
    public long EstimatedBytes { get; init; }
}
