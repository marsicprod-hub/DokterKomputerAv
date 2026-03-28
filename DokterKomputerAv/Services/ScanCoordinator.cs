using SystemGuardian.Contracts;
using SystemGuardian.Models;

namespace SystemGuardian.Services;

public sealed class ScanCoordinator(
    ISystemOverviewService overviewService,
    IHardwareScannerService hardwareScannerService,
    IOSDiagnosticsService osDiagnosticsService,
    IApplicationHealthService applicationHealthService) : IScanCoordinator
{
    public async Task<SystemScanReport> RunFullScanAsync(IProgress<ScanProgressUpdate>? progress, CancellationToken cancellationToken)
    {
        progress?.Report(new ScanProgressUpdate("Overview", "Collecting system profile", 0.05));
        var specs = await overviewService.GetSystemSpecsAsync(cancellationToken);

        var hardwareTask = hardwareScannerService.ScanAsync(progress, cancellationToken);
        var osTask = osDiagnosticsService.ScanAsync(progress, cancellationToken);
        var applicationsTask = applicationHealthService.ScanAsync(progress, cancellationToken);

        await Task.WhenAll(hardwareTask, osTask, applicationsTask);

        var hardware = await hardwareTask;
        var operatingSystem = await osTask;
        var applications = await applicationsTask;

        var issues = hardware.Issues
            .Concat(operatingSystem.Issues)
            .Concat(applications.Issues)
            .ToList();

        var recommendations = BuildRecommendations(issues, applications.CacheCandidates);
        var healthScore = CalculateHealthScore(issues);
        var criticalIssueCount = issues.Count(issue => issue.Severity == DiagnosticSeverity.Critical);
        var warningIssueCount = issues.Count(issue => issue.Severity == DiagnosticSeverity.Warning);

        progress?.Report(new ScanProgressUpdate("Complete", "System scan finished", 1.0));

        return new SystemScanReport
        {
            Specs = specs,
            HealthScore = healthScore,
            CriticalIssueCount = criticalIssueCount,
            WarningIssueCount = warningIssueCount,
            Hardware = hardware,
            OperatingSystem = operatingSystem,
            Applications = applications,
            Issues = issues,
            RecommendedRepairs = recommendations
        };
    }

    private static IReadOnlyList<RepairRecommendation> BuildRecommendations(
        IReadOnlyList<DiagnosticIssue> issues,
        IReadOnlyList<CacheCandidate> cacheCandidates)
    {
        var recommendations = new List<RepairRecommendation>();

        foreach (var issue in issues)
        {
            if (issue.RecommendedAction is null)
            {
                continue;
            }

            recommendations.Add(new RepairRecommendation
            {
                ActionType = issue.RecommendedAction.Value,
                Title = issue.Title,
                Description = issue.Description,
                Target = issue.Target,
                RequiresElevation = issue.RecommendedAction is RepairActionType.RunSystemFileCheck
                    or RepairActionType.RunDismRestoreHealth
                    or RepairActionType.RestartService
            });
        }

        recommendations.AddRange(cacheCandidates.Select(candidate => new RepairRecommendation
        {
            ActionType = RepairActionType.ClearApplicationCache,
            Title = $"Clear cache for {candidate.ApplicationName}",
            Description = $"This cache candidate uses approximately {FormatBytes(candidate.EstimatedBytes)}.",
            Target = candidate.CachePath,
            RequiresElevation = false
        }));

        return recommendations
            .GroupBy(item => $"{item.ActionType}:{item.Target}")
            .Select(group => group.First())
            .ToList();
    }

    private static int CalculateHealthScore(IReadOnlyList<DiagnosticIssue> issues)
    {
        var penalty = issues.Sum(issue => issue.Severity switch
        {
            DiagnosticSeverity.Critical => 20,
            DiagnosticSeverity.Warning => 8,
            _ => 2
        });

        return Math.Clamp(100 - penalty, 0, 100);
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes <= 0)
        {
            return "0 B";
        }

        var units = new[] { "B", "KB", "MB", "GB", "TB" };
        var value = (double)bytes;
        var index = 0;
        while (value >= 1024 && index < units.Length - 1)
        {
            value /= 1024;
            index++;
        }

        return $"{value:0.0} {units[index]}";
    }
}
