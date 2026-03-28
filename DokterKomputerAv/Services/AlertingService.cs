using SystemGuardian.Contracts;
using SystemGuardian.Models;

namespace SystemGuardian.Services;

public sealed class AlertingService : IAlertingService
{
    private readonly Dictionary<string, DateTimeOffset> _lastRaisedAt = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    public IReadOnlyList<AlertNotification> Evaluate(LiveTelemetrySnapshot snapshot, SystemGuardianSettings settings)
    {
        if (!settings.EnableRealtimeAlerts)
        {
            return [];
        }

        var alerts = new List<AlertNotification>();
        TryRaise(
            alerts,
            "cpu-high",
            snapshot.CpuLoadPercent >= settings.CpuAlertThresholdPercent,
            settings.AlertCooldownSeconds,
            () => new AlertNotification
            {
                Key = "cpu-high",
                Title = "CPU usage exceeded threshold",
                Message = $"CPU load reached {snapshot.CpuLoadPercent:0.0}% (threshold {settings.CpuAlertThresholdPercent:0.0}%).",
                Severity = snapshot.CpuLoadPercent >= 98 ? DiagnosticSeverity.Critical : DiagnosticSeverity.Warning
            });

        TryRaise(
            alerts,
            "memory-high",
            snapshot.MemoryUsagePercent >= settings.MemoryAlertThresholdPercent,
            settings.AlertCooldownSeconds,
            () => new AlertNotification
            {
                Key = "memory-high",
                Title = "Memory usage exceeded threshold",
                Message = $"Memory pressure reached {snapshot.MemoryUsagePercent:0.0}% (threshold {settings.MemoryAlertThresholdPercent:0.0}%).",
                Severity = snapshot.MemoryUsagePercent >= 97 ? DiagnosticSeverity.Critical : DiagnosticSeverity.Warning
            });

        TryRaise(
            alerts,
            $"disk-high:{snapshot.DiskLabel}",
            snapshot.DiskUsagePercent >= settings.DiskAlertThresholdPercent,
            settings.AlertCooldownSeconds,
            () => new AlertNotification
            {
                Key = $"disk-high:{snapshot.DiskLabel}",
                Title = $"{snapshot.DiskLabel} usage exceeded threshold",
                Message = $"{snapshot.DiskLabel} is {snapshot.DiskUsagePercent:0.0}% full (threshold {settings.DiskAlertThresholdPercent:0.0}%).",
                Severity = snapshot.DiskUsagePercent >= 99 ? DiagnosticSeverity.Critical : DiagnosticSeverity.Warning
            });

        return alerts;
    }

    private void TryRaise(
        ICollection<AlertNotification> alerts,
        string key,
        bool condition,
        int cooldownSeconds,
        Func<AlertNotification> factory)
    {
        if (!condition)
        {
            return;
        }

        lock (_gate)
        {
            if (_lastRaisedAt.TryGetValue(key, out var lastRaisedAt) &&
                DateTimeOffset.Now - lastRaisedAt < TimeSpan.FromSeconds(Math.Clamp(cooldownSeconds, 10, 86400)))
            {
                return;
            }

            _lastRaisedAt[key] = DateTimeOffset.Now;
        }

        alerts.Add(factory());
    }
}
