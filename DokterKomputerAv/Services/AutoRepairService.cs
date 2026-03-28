using System.Diagnostics;
using System.ServiceProcess;
using SystemGuardian.Contracts;
using SystemGuardian.Models;

namespace SystemGuardian.Services;

public sealed class AutoRepairService(
    IElevationService elevationService,
    ISystemCommandRunner commandRunner,
    ISettingsService settingsService) : IAutoRepairService
{
    public async Task<IReadOnlyList<RepairResult>> ApplyRepairsAsync(
        IReadOnlyList<RepairRecommendation> repairs,
        IProgress<ScanProgressUpdate>? progress,
        CancellationToken cancellationToken)
    {
        var results = new List<RepairResult>();

        if (repairs.Any(repair => repair.RequiresElevation) && !elevationService.IsElevated)
        {
            results.Add(
                new RepairResult
                {
                    ActionType = repairs.First().ActionType,
                    Success = false,
                    Message = "Administrator privileges are required before protected repair actions can run."
                });

            return results;
        }

        for (var index = 0; index < repairs.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var repair = repairs[index];
            var percent = repairs.Count == 0 ? 1.0 : (index + 1d) / repairs.Count;
            progress?.Report(new ScanProgressUpdate("Repair", $"Executing {repair.Title}", percent));

            results.Add(await ApplyRepairAsync(repair, settingsService.Current, cancellationToken));
        }

        return results;
    }

    private async Task<RepairResult> ApplyRepairAsync(
        RepairRecommendation repair,
        SystemGuardianSettings settings,
        CancellationToken cancellationToken)
    {
        var policyDecision = ValidateRepairPolicy(repair, settings);
        if (policyDecision is not null)
        {
            return policyDecision;
        }

        return repair.ActionType switch
        {
            RepairActionType.ClearTemporaryFiles => await ClearTemporaryStorageAsync(repair.Target, settings, cancellationToken),
            RepairActionType.RunSystemFileCheck => await RunCommandRepairAsync("sfc.exe", "/scannow", repair, cancellationToken),
            RepairActionType.RunDismRestoreHealth => await RunCommandRepairAsync("dism.exe", "/online /cleanup-image /restorehealth", repair, cancellationToken),
            RepairActionType.RestartService => RestartService(repair.Target),
            RepairActionType.TerminateProcess => TerminateProcess(repair.Target),
            RepairActionType.ClearApplicationCache => await ClearDirectoryAsync(repair.Target ?? string.Empty, repair.ActionType, settings, cancellationToken),
            _ => new RepairResult
            {
                ActionType = repair.ActionType,
                Target = repair.Target,
                Success = false,
                Message = "Unsupported repair action."
            }
        };
    }

    private static RepairResult? ValidateRepairPolicy(RepairRecommendation repair, SystemGuardianSettings settings)
    {
        if (repair.ActionType == RepairActionType.TerminateProcess && !settings.AllowProcessTermination)
        {
            return DisabledByPolicy(repair, "Process termination is disabled by settings.");
        }

        if (repair.ActionType == RepairActionType.RestartService && !settings.AllowServiceRestart)
        {
            return DisabledByPolicy(repair, "Service restart is disabled by settings.");
        }

        if ((repair.ActionType == RepairActionType.RunDismRestoreHealth || repair.ActionType == RepairActionType.RunSystemFileCheck)
            && !settings.AllowSystemImageRepair)
        {
            return DisabledByPolicy(repair, "System image repair commands are disabled by settings.");
        }

        if ((repair.ActionType == RepairActionType.ClearTemporaryFiles || repair.ActionType == RepairActionType.ClearApplicationCache)
            && !settings.AllowTemporaryCleanup)
        {
            return DisabledByPolicy(repair, "Temporary and cache cleanup is disabled by settings.");
        }

        if ((repair.ActionType == RepairActionType.TerminateProcess || repair.ActionType == RepairActionType.RestartService)
            && !settings.EnableAggressiveRepairs)
        {
            return DisabledByPolicy(repair, "Aggressive repairs are disabled. Enable them in settings first.");
        }

        return null;
    }

    private static RepairResult DisabledByPolicy(RepairRecommendation repair, string message)
    {
        return new RepairResult
        {
            ActionType = repair.ActionType,
            Target = repair.Target,
            Success = false,
            Message = message
        };
    }

    private async Task<RepairResult> RunCommandRepairAsync(
        string executable,
        string arguments,
        RepairRecommendation repair,
        CancellationToken cancellationToken)
    {
        var result = await commandRunner.RunAsync(executable, arguments, runAsAdministrator: false, cancellationToken);
        var output = string.Join(
            Environment.NewLine,
            new[] { result.StandardOutput, result.StandardError }.Where(value => !string.IsNullOrWhiteSpace(value)));

        return new RepairResult
        {
            ActionType = repair.ActionType,
            Target = repair.Target,
            Success = result.Success,
            Output = output,
            Message = result.Success
                ? $"{repair.Title} completed with exit code {result.ExitCode}."
                : string.IsNullOrWhiteSpace(output) ? $"Repair command failed with exit code {result.ExitCode}." : output
        };
    }

    private static RepairResult TerminateProcess(string? target)
    {
        if (!int.TryParse(target, out var processId))
        {
            return new RepairResult
            {
                ActionType = RepairActionType.TerminateProcess,
                Target = target,
                Success = false,
                Message = "Missing process id."
            };
        }

        try
        {
            using var process = Process.GetProcessById(processId);
            var name = process.ProcessName;
            process.Kill(entireProcessTree: true);
            process.WaitForExit(5000);

            return new RepairResult
            {
                ActionType = RepairActionType.TerminateProcess,
                Target = target,
                Success = true,
                Message = $"Process {name} ({processId}) terminated."
            };
        }
        catch (Exception ex)
        {
            return new RepairResult
            {
                ActionType = RepairActionType.TerminateProcess,
                Target = target,
                Success = false,
                Message = ex.Message
            };
        }
    }

    private static RepairResult RestartService(string? serviceName)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(serviceName))
        {
            return new RepairResult
            {
                ActionType = RepairActionType.RestartService,
                Target = serviceName,
                Success = false,
                Message = "Service restart is only supported on Windows with a valid service name."
            };
        }

        try
        {
            using var controller = new ServiceController(serviceName);
            controller.Refresh();

            if (controller.Status != ServiceControllerStatus.Stopped &&
                controller.Status != ServiceControllerStatus.StopPending)
            {
                controller.Stop();
                controller.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30));
            }

            controller.Start();
            controller.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(30));

            return new RepairResult
            {
                ActionType = RepairActionType.RestartService,
                Target = serviceName,
                Success = true,
                Message = $"{serviceName} restarted."
            };
        }
        catch (Exception ex)
        {
            return new RepairResult
            {
                ActionType = RepairActionType.RestartService,
                Target = serviceName,
                Success = false,
                Message = ex.Message
            };
        }
    }

    private static async Task<RepairResult> ClearTemporaryStorageAsync(
        string? target,
        SystemGuardianSettings settings,
        CancellationToken cancellationToken)
    {
        var targets = new List<string>();
        if (string.Equals(target, "__clear_all_temp__", StringComparison.OrdinalIgnoreCase))
        {
            targets.Add(Path.GetTempPath());

            if (OperatingSystem.IsWindows())
            {
                var windowsTemp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");
                targets.Add(windowsTemp);
            }
        }
        else if (!string.IsNullOrWhiteSpace(target))
        {
            targets.Add(target);
        }
        else
        {
            targets.Add(Path.GetTempPath());
        }

        var deletedDirectories = 0;
        var deletedFiles = 0;
        long freedBytes = 0;
        var failures = new List<string>();

        foreach (var path in targets.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var result = await ClearDirectoryAsync(path, RepairActionType.ClearTemporaryFiles, settings, cancellationToken);
            if (result.Success)
            {
                ParseCleanupOutput(result.Output, ref deletedFiles, ref deletedDirectories, ref freedBytes);
            }
            else
            {
                failures.Add(result.Message);
            }
        }

        return new RepairResult
        {
            ActionType = RepairActionType.ClearTemporaryFiles,
            Target = string.Join("; ", targets),
            Success = failures.Count == 0,
            Output = $"files={deletedFiles};directories={deletedDirectories};bytes={freedBytes}",
            Message = failures.Count == 0
                ? $"Cleared {deletedFiles} files, {deletedDirectories} directories, reclaimed {FormatBytes(freedBytes)}."
                : string.Join(" | ", failures)
        };
    }

    private static void ParseCleanupOutput(string? output, ref int deletedFiles, ref int deletedDirectories, ref long freedBytes)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return;
        }

        var parts = output.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var part in parts)
        {
            var tokens = part.Split('=', 2);
            if (tokens.Length != 2)
            {
                continue;
            }

            switch (tokens[0])
            {
                case "files" when int.TryParse(tokens[1], out var files):
                    deletedFiles += files;
                    break;
                case "directories" when int.TryParse(tokens[1], out var directories):
                    deletedDirectories += directories;
                    break;
                case "bytes" when long.TryParse(tokens[1], out var bytes):
                    freedBytes += bytes;
                    break;
            }
        }
    }

    private static Task<RepairResult> ClearDirectoryAsync(
        string path,
        RepairActionType actionType,
        SystemGuardianSettings settings,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return Task.FromResult(
                new RepairResult
                {
                    ActionType = actionType,
                    Target = path,
                    Success = false,
                    Message = $"Directory not found: {path}"
                });
        }

        if (settings.PathExclusions.Any(exclusion => path.Contains(exclusion, StringComparison.OrdinalIgnoreCase)))
        {
            return Task.FromResult(
                new RepairResult
                {
                    ActionType = actionType,
                    Target = path,
                    Success = false,
                    Message = $"Cleanup skipped because the path matches an exclusion rule: {path}"
                });
        }

        try
        {
            var deletedFiles = 0;
            var deletedDirectories = 0;
            long freedBytes = 0;

            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    var info = new FileInfo(file);
                    freedBytes += info.Exists ? info.Length : 0;
                    File.SetAttributes(file, FileAttributes.Normal);
                    File.Delete(file);
                    deletedFiles++;
                }
                catch
                {
                }
            }

            foreach (var directory in Directory.EnumerateDirectories(path, "*", SearchOption.AllDirectories).OrderByDescending(value => value.Length))
            {
                try
                {
                    Directory.Delete(directory, recursive: false);
                    deletedDirectories++;
                }
                catch
                {
                }
            }

            return Task.FromResult(
                new RepairResult
                {
                    ActionType = actionType,
                    Target = path,
                    Success = true,
                    Output = $"files={deletedFiles};directories={deletedDirectories};bytes={freedBytes}",
                    Message = $"Cleared {path}."
                });
        }
        catch (Exception ex)
        {
            return Task.FromResult(
                new RepairResult
                {
                    ActionType = actionType,
                    Target = path,
                    Success = false,
                    Message = ex.Message
                });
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
}
