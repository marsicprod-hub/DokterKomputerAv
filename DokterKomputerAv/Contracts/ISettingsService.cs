using SystemGuardian.Models;

namespace SystemGuardian.Contracts;

public interface ISettingsService
{
    SystemGuardianSettings Current { get; }
    Task<SystemGuardianSettings> LoadAsync(CancellationToken cancellationToken);
    Task SaveAsync(SystemGuardianSettings settings, CancellationToken cancellationToken);
}
