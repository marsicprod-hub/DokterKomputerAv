using System.Diagnostics;
using SystemGuardian.Contracts;
using SystemGuardian.Models;

namespace SystemGuardian.Services;

public sealed class ProcessCommandRunner : ISystemCommandRunner
{
    public async Task<CommandExecutionResult> RunAsync(
        string fileName,
        string arguments,
        bool runAsAdministrator,
        CancellationToken cancellationToken)
    {
        try
        {
            var startInfo = new ProcessStartInfo(fileName, arguments)
            {
                UseShellExecute = runAsAdministrator,
                Verb = runAsAdministrator && OperatingSystem.IsWindows() ? "runas" : string.Empty,
                CreateNoWindow = true,
                RedirectStandardOutput = !runAsAdministrator,
                RedirectStandardError = !runAsAdministrator
            };

            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                return new CommandExecutionResult
                {
                    ExitCode = -1,
                    StandardError = $"Unable to start {fileName}."
                };
            }

            if (runAsAdministrator)
            {
                await process.WaitForExitAsync(cancellationToken);
                return new CommandExecutionResult { ExitCode = process.ExitCode };
            }

            var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);

            await process.WaitForExitAsync(cancellationToken);

            return new CommandExecutionResult
            {
                ExitCode = process.ExitCode,
                StandardOutput = await outputTask,
                StandardError = await errorTask
            };
        }
        catch (Exception ex)
        {
            return new CommandExecutionResult
            {
                ExitCode = -1,
                StandardError = ex.Message
            };
        }
    }
}
