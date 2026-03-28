using SystemGuardian.Models;

namespace SystemGuardian.Contracts;

public interface ISystemOverviewService
{
    Task<SystemSpecs> GetSystemSpecsAsync(CancellationToken cancellationToken);
}
