using SystemGuardian.Models;

namespace SystemGuardian.Contracts;

public interface IAlertingService
{
    IReadOnlyList<AlertNotification> Evaluate(LiveTelemetrySnapshot snapshot, SystemGuardianSettings settings);
}
