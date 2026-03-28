using System.Management;
using System.Runtime.Versioning;
using SystemGuardian.Contracts;
using SystemGuardian.Models;

namespace SystemGuardian.Services;

public sealed class LiveTelemetryService : ILiveTelemetryService
{
    public Task<LiveTelemetrySnapshot> ReadSnapshotAsync(CancellationToken cancellationToken)
    {
        return Task.Run(
            () =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                var cpuLoad = OperatingSystem.IsWindows() ? ReadCpuLoadPercent() : 0;
                var memoryUsage = OperatingSystem.IsWindows() ? ReadMemoryUsagePercent() : 0;
                var (diskUsagePercent, diskLabel) = ReadSystemDriveUsage();

                return new LiveTelemetrySnapshot
                {
                    Timestamp = DateTimeOffset.Now,
                    CpuLoadPercent = cpuLoad,
                    MemoryUsagePercent = memoryUsage,
                    DiskUsagePercent = diskUsagePercent,
                    DiskLabel = diskLabel
                };
            },
            cancellationToken);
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
    private static double ReadMemoryUsagePercent()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem");
            foreach (var item in searcher.Get().OfType<ManagementObject>())
            {
                var totalKb = Convert.ToDouble(item["TotalVisibleMemorySize"] ?? 0d);
                var freeKb = Convert.ToDouble(item["FreePhysicalMemory"] ?? 0d);
                if (totalKb <= 0)
                {
                    return 0;
                }

                return ((totalKb - freeKb) / totalKb) * 100;
            }
        }
        catch
        {
        }

        return 0;
    }

    private static (double UsedPercent, string Label) ReadSystemDriveUsage()
    {
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory) ?? Path.GetPathRoot(Environment.CurrentDirectory);
            if (string.IsNullOrWhiteSpace(root))
            {
                return (0, "Disk");
            }

            var drive = new DriveInfo(root);
            if (!drive.IsReady || drive.TotalSize <= 0)
            {
                return (0, root);
            }

            var usedPercent = ((drive.TotalSize - drive.AvailableFreeSpace) / (double)drive.TotalSize) * 100;
            return (usedPercent, drive.Name);
        }
        catch
        {
            return (0, "Disk");
        }
    }
}
