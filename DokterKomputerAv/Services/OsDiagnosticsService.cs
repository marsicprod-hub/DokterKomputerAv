using Microsoft.Win32;
using System.Runtime.Versioning;
using System.ServiceProcess;
using System.Text;
using SystemGuardian.Contracts;
using SystemGuardian.Models;

namespace SystemGuardian.Services;

public sealed class OsDiagnosticsService(
    ISystemCommandRunner commandRunner,
    IElevationService elevationService) : IOSDiagnosticsService
{
    private static readonly string[] CriticalServiceNames =
    [
        "wuauserv",
        "BITS",
        "TrustedInstaller",
        "EventLog",
        "Winmgmt"
    ];

    public async Task<OsDiagnosticReport> ScanAsync(IProgress<ScanProgressUpdate>? progress, CancellationToken cancellationToken)
    {
        var issues = new List<DiagnosticIssue>();

        progress?.Report(new ScanProgressUpdate("Operating System", "Measuring temporary storage", 0.15));
        var userTempPath = Path.GetTempPath();
        var windowsTempPath = OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp")
            : string.Empty;

        var userTempBytes = await Task.Run(() => CalculateDirectorySize(userTempPath), cancellationToken);
        var windowsTempBytes = string.IsNullOrWhiteSpace(windowsTempPath)
            ? 0
            : await Task.Run(() => CalculateDirectorySize(windowsTempPath), cancellationToken);

        if (userTempBytes + windowsTempBytes >= 1024L * 1024L * 1024L)
        {
            issues.Add(new DiagnosticIssue
            {
                Source = "Operating System",
                Title = "Temporary storage usage is high",
                Description = $"User and Windows temp folders are using {FormatMegabytes(userTempBytes + windowsTempBytes)}.",
                Severity = DiagnosticSeverity.Warning,
                RecommendedAction = RepairActionType.ClearTemporaryFiles,
                Target = "__clear_all_temp__"
            });
        }

        progress?.Report(new ScanProgressUpdate("Operating System", "Checking autoruns, updates, and reboot state", 0.4));
        var brokenStartupEntryCount = OperatingSystem.IsWindows() ? DetectBrokenRunEntries() : 0;
        var hasPendingUpdates = OperatingSystem.IsWindows() && HasPendingWindowsUpdate();
        var hasPendingReboot = OperatingSystem.IsWindows() && HasPendingReboot();

        if (brokenStartupEntryCount > 0)
        {
            issues.Add(new DiagnosticIssue
            {
                Source = "Operating System",
                Title = "Broken autorun registry entries were found",
                Description = $"{brokenStartupEntryCount} startup entry or entries point to files that no longer exist.",
                Severity = DiagnosticSeverity.Warning
            });
        }

        if (hasPendingUpdates)
        {
            issues.Add(new DiagnosticIssue
            {
                Source = "Operating System",
                Title = "Windows Update has incomplete work pending",
                Description = "Pending Windows Update state can block servicing and leave the system partially patched.",
                Severity = DiagnosticSeverity.Warning
            });
        }

        if (hasPendingReboot)
        {
            issues.Add(new DiagnosticIssue
            {
                Source = "Operating System",
                Title = "The operating system is waiting for a reboot",
                Description = "A pending reboot was detected in the servicing registry state.",
                Severity = DiagnosticSeverity.Warning
            });
        }

        progress?.Report(new ScanProgressUpdate("Operating System", "Inspecting critical Windows services", 0.6));
        var serviceHealth = OperatingSystem.IsWindows() ? ReadCriticalServiceHealth() : [];

        foreach (var unhealthyService in serviceHealth.Where(service => !service.IsHealthy))
        {
            issues.Add(new DiagnosticIssue
            {
                Source = "Operating System",
                Title = $"{unhealthyService.DisplayName} is not healthy",
                Description = $"Service {unhealthyService.ServiceName} is currently {unhealthyService.Status}.",
                Severity = DiagnosticSeverity.Warning,
                RecommendedAction = RepairActionType.RestartService,
                Target = unhealthyService.RecommendedRepairTarget
            });
        }

        progress?.Report(new ScanProgressUpdate("Operating System", "Running image and file integrity checks", 0.85));
        var integrityCheckExecuted = false;
        var dismHealthCheckExecuted = false;
        bool? componentStoreHealthy = null;

        if (OperatingSystem.IsWindows())
        {
            var integrityResult = await commandRunner.RunAsync("sfc.exe", "/verifyonly", runAsAdministrator: false, cancellationToken);
            integrityCheckExecuted = integrityResult.ExitCode >= 0;

            var integrityOutput = (integrityResult.StandardOutput + Environment.NewLine + integrityResult.StandardError).ToLowerInvariant();
            if (integrityOutput.Contains("integrity violations"))
            {
                issues.Add(new DiagnosticIssue
                {
                    Source = "Operating System",
                    Title = "System file corruption was reported",
                    Description = "The Windows system file checker found integrity violations.",
                    Severity = DiagnosticSeverity.Critical,
                    RecommendedAction = RepairActionType.RunSystemFileCheck
                });
            }

            if (elevationService.IsElevated)
            {
                var dismResult = await commandRunner.RunAsync(
                    "dism.exe",
                    "/online /cleanup-image /checkhealth",
                    runAsAdministrator: false,
                    cancellationToken);

                dismHealthCheckExecuted = dismResult.ExitCode >= 0;
                var dismOutput = (dismResult.StandardOutput + Environment.NewLine + dismResult.StandardError).ToLowerInvariant();

                if (dismOutput.Contains("component store is repairable"))
                {
                    componentStoreHealthy = false;
                    issues.Add(new DiagnosticIssue
                    {
                        Source = "Operating System",
                        Title = "The Windows component store is repairable",
                        Description = "DISM reported that the component store can be repaired.",
                        Severity = DiagnosticSeverity.Critical,
                        RecommendedAction = RepairActionType.RunDismRestoreHealth
                    });
                }
                else if (dismOutput.Contains("no component store corruption detected"))
                {
                    componentStoreHealthy = true;
                }
            }
        }

        return new OsDiagnosticReport
        {
            HasPendingWindowsUpdates = hasPendingUpdates,
            HasPendingReboot = hasPendingReboot,
            HasRegistryAnomalies = brokenStartupEntryCount > 0,
            BrokenStartupEntryCount = brokenStartupEntryCount,
            TemporaryFileBytes = userTempBytes,
            WindowsTemporaryFileBytes = windowsTempBytes,
            IntegrityCheckExecuted = integrityCheckExecuted,
            DismHealthCheckExecuted = dismHealthCheckExecuted,
            ComponentStoreHealthy = componentStoreHealthy,
            ServiceHealth = serviceHealth,
            Issues = issues
        };
    }

    [SupportedOSPlatform("windows")]
    private static IReadOnlyList<ServiceHealthSnapshot> ReadCriticalServiceHealth()
    {
        var snapshots = new List<ServiceHealthSnapshot>();

        foreach (var serviceName in CriticalServiceNames)
        {
            try
            {
                using var controller = new ServiceController(serviceName);
                snapshots.Add(
                    new ServiceHealthSnapshot
                    {
                        ServiceName = controller.ServiceName,
                        DisplayName = controller.DisplayName,
                        Status = controller.Status.ToString(),
                        IsHealthy = controller.Status is ServiceControllerStatus.Running or ServiceControllerStatus.StartPending,
                        RecommendedRepairTarget = controller.ServiceName
                    });
            }
            catch
            {
                snapshots.Add(
                    new ServiceHealthSnapshot
                    {
                        ServiceName = serviceName,
                        DisplayName = serviceName,
                        Status = "Unavailable",
                        IsHealthy = false,
                        RecommendedRepairTarget = serviceName
                    });
            }
        }

        return snapshots;
    }

    [SupportedOSPlatform("windows")]
    private static int DetectBrokenRunEntries()
    {
        return CountBrokenRunEntries(Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
            + CountBrokenRunEntries(Registry.LocalMachine.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
            + CountBrokenRunEntries(Registry.LocalMachine.OpenSubKey(@"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run"));
    }

    [SupportedOSPlatform("windows")]
    private static int CountBrokenRunEntries(RegistryKey? key)
    {
        if (key is null)
        {
            return 0;
        }

        using (key)
        {
            var count = 0;
            foreach (var valueName in key.GetValueNames())
            {
                var rawValue = key.GetValue(valueName)?.ToString();
                if (string.IsNullOrWhiteSpace(rawValue))
                {
                    continue;
                }

                var expanded = Environment.ExpandEnvironmentVariables(rawValue);
                var executablePath = ExtractExecutablePath(expanded);
                if (!string.IsNullOrWhiteSpace(executablePath) && !File.Exists(executablePath))
                {
                    count++;
                }
            }

            return count;
        }
    }

    private static string? ExtractExecutablePath(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return null;
        }

        if (command.StartsWith('\"'))
        {
            var endIndex = command.IndexOf('\"', 1);
            return endIndex > 1 ? command[1..endIndex] : null;
        }

        var builder = new StringBuilder();
        foreach (var character in command)
        {
            if (character == ' ')
            {
                break;
            }

            builder.Append(character);
        }

        return builder.Length == 0 ? null : builder.ToString();
    }

    [SupportedOSPlatform("windows")]
    private static bool HasPendingWindowsUpdate()
    {
        return Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired") is not null
            || Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Services\Pending") is not null;
    }

    [SupportedOSPlatform("windows")]
    private static bool HasPendingReboot()
    {
        return Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending") is not null
            || Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager")?.GetValue("PendingFileRenameOperations") is not null
            || Convert.ToInt32(Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Updates")?.GetValue("UpdateExeVolatile", 0) ?? 0) != 0;
    }

    private static long CalculateDirectorySize(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return 0;
        }

        try
        {
            return Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                .Select(
                    file =>
                    {
                        try
                        {
                            return new FileInfo(file).Length;
                        }
                        catch
                        {
                            return 0L;
                        }
                    })
                .Sum();
        }
        catch
        {
            return 0;
        }
    }

    private static string FormatMegabytes(long bytes)
    {
        var mb = bytes / 1024d / 1024d;
        return $"{mb:0.0} MB";
    }
}
