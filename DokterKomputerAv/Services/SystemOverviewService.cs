using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SystemGuardian.Contracts;
using SystemGuardian.Models;

namespace SystemGuardian.Services;

public sealed class SystemOverviewService : ISystemOverviewService
{
    public Task<SystemSpecs> GetSystemSpecsAsync(CancellationToken cancellationToken)
    {
        return Task.Run(
            () =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                var cpu = RuntimeInformation.ProcessArchitecture.ToString();
                var memory = "Unavailable";

                if (OperatingSystem.IsWindows())
                {
                    cpu = ReadSingleWmiValue("SELECT Name FROM Win32_Processor", "Name") ?? cpu;
                    memory = ReadTotalMemory() ?? memory;
                }

                return new SystemSpecs
                {
                    DeviceName = Environment.MachineName,
                    CpuName = cpu,
                    TotalMemory = memory,
                    OperatingSystem = RuntimeInformation.OSDescription
                };
            },
            cancellationToken);
    }

    [SupportedOSPlatform("windows")]
    private static string? ReadSingleWmiValue(string query, string propertyName)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(query);
            foreach (var item in searcher.Get().OfType<ManagementObject>())
            {
                return item[propertyName]?.ToString();
            }
        }
        catch
        {
        }

        return null;
    }

    private static string FormatBytes(long bytes)
    {
        var gb = bytes / 1024d / 1024d / 1024d;
        return gb.ToString("0.0", CultureInfo.InvariantCulture) + " GB";
    }

    [SupportedOSPlatform("windows")]
    private static string? ReadTotalMemory()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");
            foreach (var item in searcher.Get().OfType<ManagementObject>())
            {
                if (long.TryParse(item["TotalPhysicalMemory"]?.ToString(), out var totalBytes))
                {
                    return FormatBytes(totalBytes);
                }
            }
        }
        catch
        {
        }

        return null;
    }
}
