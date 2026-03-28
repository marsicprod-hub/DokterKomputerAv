using SystemGuardian.Models;

namespace SystemGuardian.Contracts;

public interface IOSDiagnosticsService
{
    Task<OsDiagnosticReport> ScanAsync(IProgress<ScanProgressUpdate>? progress, CancellationToken cancellationToken);
}
