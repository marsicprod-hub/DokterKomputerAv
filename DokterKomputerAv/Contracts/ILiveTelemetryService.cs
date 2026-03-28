using SystemGuardian.Models;

namespace SystemGuardian.Contracts;

public interface ILiveTelemetryService
{
    Task<LiveTelemetrySnapshot> ReadSnapshotAsync(CancellationToken cancellationToken);
}
