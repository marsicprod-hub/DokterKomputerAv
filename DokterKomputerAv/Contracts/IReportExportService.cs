using SystemGuardian.Models;

namespace SystemGuardian.Contracts;

public interface IReportExportService
{
    Task<string> ExportHtmlAsync(
        SystemScanReport report,
        IReadOnlyList<DiagnosticLogEntry> history,
        CancellationToken cancellationToken);
}
