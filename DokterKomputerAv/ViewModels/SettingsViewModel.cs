using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SystemGuardian.Models;

namespace SystemGuardian.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    [ObservableProperty]
    private string monitoringIntervalMinutesText = "5";

    [ObservableProperty]
    private string liveTelemetryIntervalSecondsText = "15";

    [ObservableProperty]
    private bool enableBackgroundMonitoring = true;

    [ObservableProperty]
    private bool enableRealtimeAlerts = true;

    [ObservableProperty]
    private bool enableAggressiveRepairs;

    [ObservableProperty]
    private bool allowProcessTermination = true;

    [ObservableProperty]
    private bool allowServiceRestart = true;

    [ObservableProperty]
    private bool allowTemporaryCleanup = true;

    [ObservableProperty]
    private bool allowSystemImageRepair = true;

    [ObservableProperty]
    private string processExclusionsText = string.Empty;

    [ObservableProperty]
    private string pathExclusionsText = string.Empty;

    [ObservableProperty]
    private string cpuAlertThresholdPercentText = "90";

    [ObservableProperty]
    private string memoryAlertThresholdPercentText = "90";

    [ObservableProperty]
    private string diskAlertThresholdPercentText = "95";

    [ObservableProperty]
    private string alertCooldownSecondsText = "300";

    [ObservableProperty]
    private string settingsStatusMessage = "Settings not loaded yet.";

    public IAsyncRelayCommand? SaveSettingsCommand { get; private set; }
    public IAsyncRelayCommand? ReloadSettingsCommand { get; private set; }

    public void AttachCommands(IAsyncRelayCommand saveSettingsCommand, IAsyncRelayCommand reloadSettingsCommand)
    {
        SaveSettingsCommand = saveSettingsCommand;
        ReloadSettingsCommand = reloadSettingsCommand;
        OnPropertyChanged(nameof(SaveSettingsCommand));
        OnPropertyChanged(nameof(ReloadSettingsCommand));
    }

    public void ApplySettings(SystemGuardianSettings settings)
    {
        MonitoringIntervalMinutesText = settings.MonitoringIntervalMinutes.ToString();
        LiveTelemetryIntervalSecondsText = settings.LiveTelemetryIntervalSeconds.ToString();
        EnableBackgroundMonitoring = settings.EnableBackgroundMonitoring;
        EnableRealtimeAlerts = settings.EnableRealtimeAlerts;
        EnableAggressiveRepairs = settings.EnableAggressiveRepairs;
        AllowProcessTermination = settings.AllowProcessTermination;
        AllowServiceRestart = settings.AllowServiceRestart;
        AllowTemporaryCleanup = settings.AllowTemporaryCleanup;
        AllowSystemImageRepair = settings.AllowSystemImageRepair;
        CpuAlertThresholdPercentText = settings.CpuAlertThresholdPercent.ToString("0.0");
        MemoryAlertThresholdPercentText = settings.MemoryAlertThresholdPercent.ToString("0.0");
        DiskAlertThresholdPercentText = settings.DiskAlertThresholdPercent.ToString("0.0");
        AlertCooldownSecondsText = settings.AlertCooldownSeconds.ToString();
        ProcessExclusionsText = string.Join(Environment.NewLine, settings.ProcessExclusions);
        PathExclusionsText = string.Join(Environment.NewLine, settings.PathExclusions);
    }

    public SystemGuardianSettings BuildSettings()
    {
        var interval = int.TryParse(MonitoringIntervalMinutesText, out var minutes) ? minutes : 5;

        return new SystemGuardianSettings
        {
            MonitoringIntervalMinutes = interval,
            LiveTelemetryIntervalSeconds = int.TryParse(LiveTelemetryIntervalSecondsText, out var seconds) ? seconds : 15,
            EnableBackgroundMonitoring = EnableBackgroundMonitoring,
            EnableRealtimeAlerts = EnableRealtimeAlerts,
            EnableAggressiveRepairs = EnableAggressiveRepairs,
            AllowProcessTermination = AllowProcessTermination,
            AllowServiceRestart = AllowServiceRestart,
            AllowTemporaryCleanup = AllowTemporaryCleanup,
            AllowSystemImageRepair = AllowSystemImageRepair,
            CpuAlertThresholdPercent = double.TryParse(CpuAlertThresholdPercentText, out var cpuThreshold) ? cpuThreshold : 90,
            MemoryAlertThresholdPercent = double.TryParse(MemoryAlertThresholdPercentText, out var memoryThreshold) ? memoryThreshold : 90,
            DiskAlertThresholdPercent = double.TryParse(DiskAlertThresholdPercentText, out var diskThreshold) ? diskThreshold : 95,
            AlertCooldownSeconds = int.TryParse(AlertCooldownSecondsText, out var cooldown) ? cooldown : 300,
            ProcessExclusions = ParseLines(ProcessExclusionsText),
            PathExclusions = ParseLines(PathExclusionsText)
        };
    }

    private static IReadOnlyList<string> ParseLines(string value)
    {
        return value
            .Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
