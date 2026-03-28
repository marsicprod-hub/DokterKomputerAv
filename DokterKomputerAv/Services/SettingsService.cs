using System.Text.Json;
using SystemGuardian.Contracts;
using SystemGuardian.Models;

namespace SystemGuardian.Services;

public sealed class SettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _settingsPath;

    public SettingsService()
    {
        var root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SystemGuardian");

        Directory.CreateDirectory(root);
        _settingsPath = Path.Combine(root, "settings.json");
        Current = new SystemGuardianSettings();
    }

    public SystemGuardianSettings Current { get; private set; }

    public async Task<SystemGuardianSettings> LoadAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(_settingsPath))
            {
                Current = Normalize(Current);
                return Current;
            }

            await using var stream = File.OpenRead(_settingsPath);
            var settings = await JsonSerializer.DeserializeAsync<SystemGuardianSettings>(stream, SerializerOptions, cancellationToken)
                ?? new SystemGuardianSettings();
            Current = Normalize(settings);
            return Current;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(SystemGuardianSettings settings, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            Current = Normalize(settings);
            await using var stream = File.Create(_settingsPath);
            await JsonSerializer.SerializeAsync(stream, Current, SerializerOptions, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static SystemGuardianSettings Normalize(SystemGuardianSettings settings)
    {
        return new SystemGuardianSettings
        {
            MonitoringIntervalMinutes = Math.Clamp(settings.MonitoringIntervalMinutes, 1, 120),
            LiveTelemetryIntervalSeconds = Math.Clamp(settings.LiveTelemetryIntervalSeconds, 3, 300),
            EnableBackgroundMonitoring = settings.EnableBackgroundMonitoring,
            EnableRealtimeAlerts = settings.EnableRealtimeAlerts,
            EnableAggressiveRepairs = settings.EnableAggressiveRepairs,
            AllowProcessTermination = settings.AllowProcessTermination,
            AllowServiceRestart = settings.AllowServiceRestart,
            AllowTemporaryCleanup = settings.AllowTemporaryCleanup,
            AllowSystemImageRepair = settings.AllowSystemImageRepair,
            CpuAlertThresholdPercent = Math.Clamp(settings.CpuAlertThresholdPercent, 1, 100),
            MemoryAlertThresholdPercent = Math.Clamp(settings.MemoryAlertThresholdPercent, 1, 100),
            DiskAlertThresholdPercent = Math.Clamp(settings.DiskAlertThresholdPercent, 1, 100),
            AlertCooldownSeconds = Math.Clamp(settings.AlertCooldownSeconds, 10, 86400),
            ProcessExclusions = settings.ProcessExclusions
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList(),
            PathExclusions = settings.PathExclusions
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList()
        };
    }
}
