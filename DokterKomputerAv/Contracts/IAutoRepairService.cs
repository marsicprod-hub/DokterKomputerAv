using SystemGuardian.Models;

namespace SystemGuardian.Contracts;

public interface IAutoRepairService
{
    Task<IReadOnlyList<RepairResult>> ApplyRepairsAsync(
        IReadOnlyList<RepairRecommendation> repairs,
        IProgress<ScanProgressUpdate>? progress,
        CancellationToken cancellationToken);
}
