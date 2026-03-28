using SystemGuardian.Models;

namespace SystemGuardian.Contracts;

public interface IApplicationHealthService
{
    Task<ApplicationHealthReport> ScanAsync(IProgress<ScanProgressUpdate>? progress, CancellationToken cancellationToken);
}
