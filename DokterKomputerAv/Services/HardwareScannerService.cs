using System.Globalization;
using System.Management;
using System.Runtime.Versioning;
using SystemGuardian.Contracts;
using SystemGuardian.Models;

namespace SystemGuardian.Services;

public sealed class HardwareScannerService : IHardwareScannerService
{
    public Task<HardwareStatusReport> ScanAsync(IProgress<ScanProgressUpdate>? progress, CancellationToken cancellationToken)
    {
        return Task.Run(
            () =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                progress?.Report(new ScanProgressUpdate("Hardware", "Reading CPU telemetry", 0.15));
                var cpuTemp = OperatingSystem.IsWindows() ? ReadCpuTemperature() : null;
                var cpuLoad = OperatingSystem.IsWindows() ? ReadCpuLoadPercent() : 0;

                progress?.Report(new ScanProgressUpdate("Hardware", "Collecting memory telemetry", 0.45));
                var memory = OperatingSystem.IsWindows() ? ReadMemorySnapshot() : new MemorySnapshot();
                var memoryUsage = memory.TotalBytes <= 0
                    ? 0
                    : ((memory.TotalBytes - memory.AvailableBytes) / (double)memory.TotalBytes) * 100;

                progress?.Report(new ScanProgressUpdate("Hardware", "Evaluating storage health", 0.8));
                var smartHealthy = OperatingSystem.IsWindows() ? ReadDiskSmartStatus() : null;
                var drives = ReadDriveHealth(smartHealthy);

                var issues = new List<DiagnosticIssue>();

                if (cpuTemp is > 85)
                {
                    issues.Add(new DiagnosticIssue
                    {
                        Source = "Hardware",
                        Title = "CPU temperature is critically high",
                        Description = $"Observed CPU temperature is {cpuTemp.Value.ToString("0.0", CultureInfo.InvariantCulture)} C.",
                        Severity = DiagnosticSeverity.Critical
                    });
                }
                else if (cpuTemp is > 75)
                {
                    issues.Add(new DiagnosticIssue
                    {
                        Source = "Hardware",
                        Title = "CPU temperature is elevated",
                        Description = $"Observed CPU temperature is {cpuTemp.Value.ToString("0.0", CultureInfo.InvariantCulture)} C.",
                        Severity = DiagnosticSeverity.Warning
                    });
                }

                if (cpuLoad >= 90)
                {
                    issues.Add(new DiagnosticIssue
                    {
                        Source = "Hardware",
                        Title = "CPU load is saturated",
                        Description = $"Processor load is currently {cpuLoad.ToString("0.0", CultureInfo.InvariantCulture)}%.",
                        Severity = DiagnosticSeverity.Critical
                    });
                }
                else if (cpuLoad >= 75)
                {
                    issues.Add(new DiagnosticIssue
                    {
                        Source = "Hardware",
                        Title = "CPU load is unusually high",
                        Description = $"Processor load is currently {cpuLoad.ToString("0.0", CultureInfo.InvariantCulture)}%.",
                        Severity = DiagnosticSeverity.Warning
                    });
                }

                if (memoryUsage >= 90)
                {
                    issues.Add(new DiagnosticIssue
                    {
                        Source = "Hardware",
                        Title = "Physical memory is close to exhaustion",
                        Description = $"Physical memory utilization reached {memoryUsage.ToString("0.0", CultureInfo.InvariantCulture)}%.",
                        Severity = DiagnosticSeverity.Critical
                    });
                }
                else if (memoryUsage >= 80)
                {
                    issues.Add(new DiagnosticIssue
                    {
                        Source = "Hardware",
                        Title = "System memory usage is high",
                        Description = $"Physical memory utilization reached {memoryUsage.ToString("0.0", CultureInfo.InvariantCulture)}%.",
                        Severity = DiagnosticSeverity.Warning
                    });
                }

                foreach (var drive in drives.Where(IsDriveSpaceCritical))
                {
                    issues.Add(new DiagnosticIssue
                    {
                        Source = "Hardware",
                        Title = $"Drive {drive.DeviceId} is critically low on free space",
                        Description = drive.HealthSummary,
                        Severity = DiagnosticSeverity.Critical
                    });
                }

                foreach (var drive in drives.Where(IsDriveSpaceWarning).Except(drives.Where(IsDriveSpaceCritical)))
                {
                    issues.Add(new DiagnosticIssue
                    {
                        Source = "Hardware",
                        Title = $"Drive {drive.DeviceId} is running low on free space",
                        Description = drive.HealthSummary,
                        Severity = DiagnosticSeverity.Warning
                    });
                }

                if (smartHealthy is false)
                {
                    issues.Add(new DiagnosticIssue
                    {
                        Source = "Hardware",
                        Title = "Disk SMART predicted a storage failure",
                        Description = "One or more storage devices reported SMART failure prediction flags.",
                        Severity = DiagnosticSeverity.Critical
                    });
                }

                return new HardwareStatusReport
                {
                    CpuTemperatureCelsius = cpuTemp,
                    CpuLoadPercent = cpuLoad,
                    MemoryUsagePercent = memoryUsage,
                    TotalPhysicalMemoryBytes = memory.TotalBytes,
                    AvailablePhysicalMemoryBytes = memory.AvailableBytes,
                    DiskSmartHealthy = smartHealthy,
                    Drives = drives,
                    Issues = issues
                };
            },
            cancellationToken);
    }

    private static bool IsDriveSpaceCritical(DriveHealthInfo drive)
    {
        if (drive.SizeBytes is null || drive.FreeBytes is null || drive.SizeBytes <= 0)
        {
            return false;
        }

        var freePercent = drive.FreeBytes.Value / (double)drive.SizeBytes.Value * 100;
        return freePercent <= 5 || drive.FreeBytes <= 10L * 1024L * 1024L * 1024L;
    }

    private static bool IsDriveSpaceWarning(DriveHealthInfo drive)
    {
        if (drive.SizeBytes is null || drive.FreeBytes is null || drive.SizeBytes <= 0)
        {
            return false;
        }

        var freePercent = drive.FreeBytes.Value / (double)drive.SizeBytes.Value * 100;
        return freePercent <= 12 || drive.FreeBytes <= 25L * 1024L * 1024L * 1024L;
    }

    private static IReadOnlyList<DriveHealthInfo> ReadDriveHealth(bool? overallSmartHealthy)
    {
        var drives = DriveInfo.GetDrives()
            .Where(drive => drive.IsReady && drive.DriveType == DriveType.Fixed)
            .Select(
                drive =>
                {
                    var summary = BuildDriveSummary(drive.TotalSize, drive.AvailableFreeSpace, overallSmartHealthy);
                    return new DriveHealthInfo
                    {
                        DeviceId = drive.Name,
                        Model = "Fixed Volume",
                        InterfaceType = drive.DriveFormat,
                        SizeBytes = drive.TotalSize,
                        FreeBytes = drive.AvailableFreeSpace,
                        SmartHealthy = overallSmartHealthy,
                        HealthSummary = summary
                    };
                })
            .ToList();

        if (drives.Count > 0)
        {
            return drives;
        }

        return [];
    }

    private static string BuildDriveSummary(long totalBytes, long freeBytes, bool? smartHealthy)
    {
        var freePercent = totalBytes <= 0 ? 0 : freeBytes / (double)totalBytes * 100;
        var smart = smartHealthy switch
        {
            true => "SMART healthy",
            false => "SMART predicts failure",
            null => "SMART unavailable"
        };

        return $"{freePercent:0.0}% free, {FormatBytes(freeBytes)} available, {smart}.";
    }

    [SupportedOSPlatform("windows")]
    private static MemorySnapshot ReadMemorySnapshot()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem");

            foreach (var item in searcher.Get().OfType<ManagementObject>())
            {
                var totalKb = Convert.ToInt64(item["TotalVisibleMemorySize"] ?? 0L);
                var freeKb = Convert.ToInt64(item["FreePhysicalMemory"] ?? 0L);
                return new MemorySnapshot
                {
                    TotalBytes = totalKb * 1024,
                    AvailableBytes = freeKb * 1024
                };
            }
        }
        catch
        {
        }

        return new MemorySnapshot();
    }

    [SupportedOSPlatform("windows")]
    private static double ReadCpuLoadPercent()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT LoadPercentage FROM Win32_Processor");
            var loads = searcher.Get()
                .OfType<ManagementObject>()
                .Select(item => Convert.ToDouble(item["LoadPercentage"] ?? 0d))
                .ToList();

            return loads.Count == 0 ? 0 : loads.Average();
        }
        catch
        {
            return 0;
        }
    }

    [SupportedOSPlatform("windows")]
    private static double? ReadCpuTemperature()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                @"root\wmi",
                "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");

            var values = searcher.Get()
                .OfType<ManagementObject>()
                .Select(item => item["CurrentTemperature"])
                .Where(value => value is not null)
                .Select(value => Convert.ToDouble(value))
                .Select(value => (value / 10d) - 273.15d)
                .ToList();

            return values.Count == 0 ? null : values.Average();
        }
        catch
        {
            return null;
        }
    }

    [SupportedOSPlatform("windows")]
    private static bool? ReadDiskSmartStatus()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                @"root\wmi",
                "SELECT PredictFailure FROM MSStorageDriver_FailurePredictStatus");

            var statuses = searcher.Get()
                .OfType<ManagementObject>()
                .Select(item => item["PredictFailure"])
                .Where(value => value is not null)
                .Select(Convert.ToBoolean)
                .ToList();

            return statuses.Count == 0 ? null : statuses.All(value => value is false);
        }
        catch
        {
            return null;
        }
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

    private sealed class MemorySnapshot
    {
        public long TotalBytes { get; init; }
        public long AvailableBytes { get; init; }
    }
}
