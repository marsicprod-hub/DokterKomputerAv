using SystemGuardian.Models;

namespace SystemGuardian.Contracts;

public interface ILogStore
{
    Task<IReadOnlyList<DiagnosticLogEntry>> LoadAsync(CancellationToken cancellationToken);
    Task AppendAsync(IEnumerable<DiagnosticLogEntry> entries, CancellationToken cancellationToken);
}
