using SystemGuardian.Models;

namespace SystemGuardian.Contracts;

public interface IScanCoordinator
{
    Task<SystemScanReport> RunFullScanAsync(IProgress<ScanProgressUpdate>? progress, CancellationToken cancellationToken);
}
