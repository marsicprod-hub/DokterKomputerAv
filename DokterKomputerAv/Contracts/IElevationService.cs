namespace SystemGuardian.Contracts;

public interface IElevationService
{
    bool IsElevated { get; }
    Task<bool> TryRestartElevatedAsync(string arguments, CancellationToken cancellationToken);
}
