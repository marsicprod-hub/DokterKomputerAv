using SystemGuardian.Models;

namespace SystemGuardian.Contracts;

public interface ISystemCommandRunner
{
    Task<CommandExecutionResult> RunAsync(
        string fileName,
        string arguments,
        bool runAsAdministrator,
        CancellationToken cancellationToken);
}
