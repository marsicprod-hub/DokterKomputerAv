using SystemGuardian.Models;

namespace SystemGuardian.Contracts;

public interface IPendingRepairStore
{
    Task SaveAsync(IReadOnlyList<RepairRecommendation> repairs, CancellationToken cancellationToken);
    Task<IReadOnlyList<RepairRecommendation>> LoadAsync(CancellationToken cancellationToken);
    Task ClearAsync(CancellationToken cancellationToken);
}
