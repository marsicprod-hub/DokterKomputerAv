using Microsoft.Win32;
using System.Diagnostics;
using System.Management;
using System.Runtime.Versioning;
using SystemGuardian.Contracts;
using SystemGuardian.Models;

namespace SystemGuardian.Services;

public sealed class ApplicationHealthService(ISettingsService settingsService) : IApplicationHealthService
{
    public Task<ApplicationHealthReport> ScanAsync(IProgress<ScanProgressUpdate>? progress, CancellationToken cancellationToken)
    {
        return Task.Run(
            () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var settings = settingsService.Current;

                progress?.Report(new ScanProgressUpdate("Applications", "Enumerating installed software", 0.15));
                var installedApplications = OperatingSystem.IsWindows()
                    ? ReadInstalledApplications()
                        .Where(app => !IsExcludedName(app.Name, settings.ProcessExclusions))
                        .ToList()
                    : [];

                progress?.Report(new ScanProgressUpdate("Applications", "Sampling running processes", 0.45));
                using var processArray = new ProcessCollection(Process.GetProcesses());
                var processCpu = OperatingSystem.IsWindows() ? ReadProcessCpuPercent() : new Dictionary<int, double>();
                var processMetadata = OperatingSystem.IsWindows() ? ReadProcessMetadata() : new Dictionary<int, ProcessMetadata>();

                var entries = processArray.Items
                    .Select(process => CreateProcessEntry(process, processCpu, processMetadata))
                    .Where(entry => entry is not null)
                    .Select(entry => entry!)
                    .Where(entry => !IsExcludedName(entry.ProcessName, settings.ProcessExclusions))
                    .Where(entry => !IsExcludedPath(entry.ExecutablePath, settings.PathExclusions))
                    .OrderByDescending(entry => (entry.CpuPercent * 2) + entry.MemoryMegabytes)
                    .ToList();

                progress?.Report(new ScanProgressUpdate("Applications", "Inspecting app caches and crash telemetry", 0.75));

                var topProcesses = entries.Take(10).ToList();
                var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                var roamingAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                var cacheCandidates = DiscoverCacheCandidates(topProcesses, installedApplications, localAppData, roamingAppData)
                    .Where(candidate => !IsExcludedPath(candidate.CachePath, settings.PathExclusions))
                    .ToList();
                var crashDumpCount = CountCrashDumps(localAppData);

                var issues = new List<DiagnosticIssue>();
                var unresponsiveProcessCount = entries.Count(entry => !entry.IsResponding);
                var orphanedProcessCount = entries.Count(entry => entry.IsOrphaned);

                foreach (var process in topProcesses.Where(entry => entry.MemoryMegabytes >= 750 || entry.CpuPercent >= 35))
                {
                    issues.Add(new DiagnosticIssue
                    {
                        Source = "Applications",
                        Title = $"{process.ProcessName} is consuming excessive resources",
                        Description = $"{process.ProcessName} is using {process.MemoryMegabytes:0} MB and {process.CpuPercent:0.0}% CPU.",
                        Severity = process.MemoryMegabytes >= 1200 || process.CpuPercent >= 60
                            ? DiagnosticSeverity.Critical
                            : DiagnosticSeverity.Warning,
                        RecommendedAction = RepairActionType.TerminateProcess,
                        Target = process.ProcessId.ToString()
                    });
                }

                foreach (var process in topProcesses.Where(entry => !entry.IsResponding))
                {
                    issues.Add(new DiagnosticIssue
                    {
                        Source = "Applications",
                        Title = $"{process.ProcessName} is not responding",
                        Description = $"Process {process.ProcessName} (PID {process.ProcessId}) is unresponsive and may need to be terminated.",
                        Severity = DiagnosticSeverity.Warning,
                        RecommendedAction = RepairActionType.TerminateProcess,
                        Target = process.ProcessId.ToString()
                    });
                }

                if (orphanedProcessCount > 0)
                {
                    issues.Add(new DiagnosticIssue
                    {
                        Source = "Applications",
                        Title = "Orphaned background processes were detected",
                        Description = $"{orphanedProcessCount} process entries appear to have lost their parent process or executable path.",
                        Severity = orphanedProcessCount >= 5 ? DiagnosticSeverity.Warning : DiagnosticSeverity.Info
                    });
                }

                if (crashDumpCount > 0)
                {
                    issues.Add(new DiagnosticIssue
                    {
                        Source = "Applications",
                        Title = "Crash dumps were found in the local profile",
                        Description = $"{crashDumpCount} crash dump file(s) were found under LocalAppData\\CrashDumps, indicating recent application failures.",
                        Severity = crashDumpCount >= 10 ? DiagnosticSeverity.Warning : DiagnosticSeverity.Info
                    });
                }

                return new ApplicationHealthReport
                {
                    InstalledApplicationCount = installedApplications.Count,
                    RunningProcessCount = entries.Count,
                    UnresponsiveProcessCount = unresponsiveProcessCount,
                    OrphanedProcessCount = orphanedProcessCount,
                    CrashDumpCount = crashDumpCount,
                    TopProcesses = topProcesses,
                    InstalledApplications = installedApplications
                        .OrderBy(app => app.Name, StringComparer.OrdinalIgnoreCase)
                        .Take(12)
                        .ToList(),
                    CacheCandidates = cacheCandidates,
                    Issues = issues
                };
            },
            cancellationToken);
    }

    private static IReadOnlyList<CacheCandidate> DiscoverCacheCandidates(
        IReadOnlyList<ApplicationResourceEntry> processes,
        IReadOnlyList<InstalledApplicationInfo> installedApplications,
        string localAppData,
        string roamingAppData)
    {
        var candidates = new Dictionary<string, CacheCandidate>(StringComparer.OrdinalIgnoreCase);

        foreach (var name in processes.Select(process => process.ProcessName)
                     .Concat(installedApplications.Select(app => app.Name))
                     .Where(value => !string.IsNullOrWhiteSpace(value))
                     .Select(NormalizeApplicationToken)
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var path in BuildCacheSearchPaths(name, localAppData, roamingAppData))
            {
                if (!Directory.Exists(path))
                {
                    continue;
                }

                var estimatedBytes = EstimateDirectorySize(path);
                if (estimatedBytes < 50L * 1024L * 1024L)
                {
                    continue;
                }

                candidates[path] = new CacheCandidate
                {
                    ApplicationName = name,
                    CachePath = path,
                    EstimatedBytes = estimatedBytes
                };
            }
        }

        return candidates.Values
            .OrderByDescending(candidate => candidate.EstimatedBytes)
            .Take(20)
            .ToList();
    }

    private static IEnumerable<string> BuildCacheSearchPaths(string applicationName, string localAppData, string roamingAppData)
    {
        var tokens = new[]
        {
            applicationName,
            applicationName.Replace(" ", string.Empty, StringComparison.Ordinal),
            applicationName.Replace("-", string.Empty, StringComparison.Ordinal)
        }.Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var token in tokens)
        {
            if (!string.IsNullOrWhiteSpace(localAppData))
            {
                yield return Path.Combine(localAppData, token);
                yield return Path.Combine(localAppData, token, "Cache");
                yield return Path.Combine(localAppData, token, "Caches");
            }

            if (!string.IsNullOrWhiteSpace(roamingAppData))
            {
                yield return Path.Combine(roamingAppData, token);
                yield return Path.Combine(roamingAppData, token, "Cache");
            }
        }
    }

    private static bool IsExcludedName(string? name, IReadOnlyList<string> exclusions)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        return exclusions.Any(exclusion => name.Contains(exclusion, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsExcludedPath(string? path, IReadOnlyList<string> exclusions)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        return exclusions.Any(exclusion => path.Contains(exclusion, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeApplicationToken(string rawName)
    {
        return rawName
            .Replace(".exe", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Trim();
    }

    private static int CountCrashDumps(string localAppData)
    {
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            return 0;
        }

        var crashDumpPath = Path.Combine(localAppData, "CrashDumps");
        if (!Directory.Exists(crashDumpPath))
        {
            return 0;
        }

        try
        {
            return Directory.EnumerateFiles(crashDumpPath, "*.dmp", SearchOption.TopDirectoryOnly).Count();
        }
        catch
        {
            return 0;
        }
    }

    private static ApplicationResourceEntry? CreateProcessEntry(
        Process process,
        IReadOnlyDictionary<int, double> processCpu,
        IReadOnlyDictionary<int, ProcessMetadata> processMetadata)
    {
        try
        {
            processMetadata.TryGetValue(process.Id, out var metadata);

            return new ApplicationResourceEntry
            {
                ProcessId = process.Id,
                ProcessName = process.ProcessName,
                CpuPercent = processCpu.GetValueOrDefault(process.Id),
                MemoryMegabytes = process.WorkingSet64 / 1024d / 1024d,
                IsResponding = process.MainWindowHandle == IntPtr.Zero || process.Responding,
                IsOrphaned = metadata is not null && metadata.IsOrphaned,
                ExecutablePath = metadata?.ExecutablePath,
                StartTimeText = metadata?.StartTimeText,
                CachePath = null
            };
        }
        catch
        {
            return null;
        }
    }

    private static long EstimateDirectorySize(string path)
    {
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

    [SupportedOSPlatform("windows")]
    private static IReadOnlyList<InstalledApplicationInfo> ReadInstalledApplications()
    {
        var applications = new Dictionary<string, InstalledApplicationInfo>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, scope) in EnumerateUninstallKeys())
        {
            foreach (var app in ReadInstalledApplicationsFromHive(key, scope))
            {
                applications.TryAdd($"{app.Name}|{app.Version}|{app.Scope}", app);
            }
        }

        return applications.Values.ToList();
    }

    [SupportedOSPlatform("windows")]
    private static IEnumerable<(RegistryKey Key, string Scope)> EnumerateUninstallKeys()
    {
        var keys = new List<(RegistryKey, string)>();

        var localMachine = Registry.LocalMachine;
        var currentUser = Registry.CurrentUser;

        var key1 = localMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
        if (key1 is not null)
        {
            keys.Add((key1, "Machine"));
        }

        var key2 = localMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall");
        if (key2 is not null)
        {
            keys.Add((key2, "Machine"));
        }

        var key3 = currentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
        if (key3 is not null)
        {
            keys.Add((key3, "User"));
        }

        return keys;
    }

    [SupportedOSPlatform("windows")]
    private static IEnumerable<InstalledApplicationInfo> ReadInstalledApplicationsFromHive(RegistryKey rootKey, string scope)
    {
        using (rootKey)
        {
            foreach (var subKeyName in rootKey.GetSubKeyNames())
            {
                using var subKey = rootKey.OpenSubKey(subKeyName);
                var name = subKey?.GetValue("DisplayName")?.ToString();
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                yield return new InstalledApplicationInfo
                {
                    Name = name,
                    Publisher = subKey?.GetValue("Publisher")?.ToString() ?? string.Empty,
                    Version = subKey?.GetValue("DisplayVersion")?.ToString() ?? string.Empty,
                    InstallLocation = subKey?.GetValue("InstallLocation")?.ToString() ?? string.Empty,
                    Scope = scope,
                    RegistryKeyPath = $@"{rootKey.Name}\{subKeyName}"
                };
            }
        }
    }

    [SupportedOSPlatform("windows")]
    private static Dictionary<int, double> ReadProcessCpuPercent()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                @"root\cimv2",
                "SELECT IDProcess, PercentProcessorTime FROM Win32_PerfFormattedData_PerfProc_Process");

            return searcher.Get()
                .OfType<ManagementObject>()
                .Select(
                    item => new
                    {
                        ProcessId = Convert.ToInt32(item["IDProcess"] ?? 0),
                        Cpu = Convert.ToDouble(item["PercentProcessorTime"] ?? 0d)
                    })
                .Where(item => item.ProcessId > 0)
                .GroupBy(item => item.ProcessId)
                .ToDictionary(group => group.Key, group => group.First().Cpu / Environment.ProcessorCount);
        }
        catch
        {
            return [];
        }
    }

    [SupportedOSPlatform("windows")]
    private static Dictionary<int, ProcessMetadata> ReadProcessMetadata()
    {
        try
        {
            var metadata = new Dictionary<int, ProcessMetadata>();
            using var searcher = new ManagementObjectSearcher(
                @"root\cimv2",
                "SELECT ProcessId, ParentProcessId, ExecutablePath, CreationDate FROM Win32_Process");

            var rows = searcher.Get()
                .OfType<ManagementObject>()
                .Select(
                    item => new
                    {
                        ProcessId = Convert.ToInt32(item["ProcessId"] ?? 0),
                        ParentProcessId = Convert.ToInt32(item["ParentProcessId"] ?? 0),
                        ExecutablePath = item["ExecutablePath"]?.ToString(),
                        CreationDate = item["CreationDate"]?.ToString()
                    })
                .Where(item => item.ProcessId > 0)
                .ToList();

            var knownPids = rows.Select(row => row.ProcessId).ToHashSet();

            foreach (var row in rows)
            {
                metadata[row.ProcessId] = new ProcessMetadata
                {
                    ExecutablePath = row.ExecutablePath,
                    StartTimeText = ConvertWmiTime(row.CreationDate),
                    IsOrphaned = row.ParentProcessId > 0 && !knownPids.Contains(row.ParentProcessId)
                        || (!string.IsNullOrWhiteSpace(row.ExecutablePath) && !File.Exists(row.ExecutablePath))
                };
            }

            return metadata;
        }
        catch
        {
            return [];
        }
    }

    [SupportedOSPlatform("windows")]
    private static string? ConvertWmiTime(string? creationDate)
    {
        if (string.IsNullOrWhiteSpace(creationDate))
        {
            return null;
        }

        try
        {
            var dt = ManagementDateTimeConverter.ToDateTime(creationDate);
            return dt.ToString("dd MMM yyyy HH:mm");
        }
        catch
        {
            return null;
        }
    }

    private sealed class ProcessCollection(Process[] items) : IDisposable
    {
        public IReadOnlyList<Process> Items { get; } = items;

        public void Dispose()
        {
            foreach (var item in Items)
            {
                item.Dispose();
            }
        }
    }

    private sealed class ProcessMetadata
    {
        public string? ExecutablePath { get; init; }
        public string? StartTimeText { get; init; }
        public bool IsOrphaned { get; init; }
    }
}
