using SystemGuardian.Models;

namespace SystemGuardian.Contracts;

public interface IHardwareScannerService
{
    Task<HardwareStatusReport> ScanAsync(IProgress<ScanProgressUpdate>? progress, CancellationToken cancellationToken);
}
