using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Globalization;
using SystemGuardian.Contracts;
using SystemGuardian.Models;

namespace SystemGuardian.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly IScanCoordinator _scanCoordinator;
    private readonly ILiveTelemetryService _liveTelemetryService;
    private readonly IAlertingService _alertingService;
    private readonly IAutoRepairService _autoRepairService;
    private readonly ILogStore _logStore;
    private readonly IPendingRepairStore _pendingRepairStore;
    private readonly IReportExportService _reportExportService;
    private readonly ISettingsService _settingsService;
    private readonly IElevationService _elevationService;
    private readonly CancellationTokenSource _monitoringCts = new();
    private readonly CancellationTokenSource _telemetryCts = new();
    private SystemScanReport? _latestReport;

    public MainViewModel(
        IScanCoordinator scanCoordinator,
        ILiveTelemetryService liveTelemetryService,
        IAlertingService alertingService,
        IAutoRepairService autoRepairService,
        ILogStore logStore,
        IPendingRepairStore pendingRepairStore,
        IReportExportService reportExportService,
        ISettingsService settingsService,
        IElevationService elevationService)
    {
        _scanCoordinator = scanCoordinator;
        _liveTelemetryService = liveTelemetryService;
        _alertingService = alertingService;
        _autoRepairService = autoRepairService;
        _logStore = logStore;
        _pendingRepairStore = pendingRepairStore;
        _reportExportService = reportExportService;
        _settingsService = settingsService;
        _elevationService = elevationService;

        Dashboard = new DashboardViewModel();
        RepairCenter = new RepairCenterViewModel();
        Logs = new LogsViewModel();
        Settings = new SettingsViewModel();

        Dashboard.AttachCommands(ScanNowCommand);
        RepairCenter.AttachCommands(ApplyRecommendedRepairsCommand, ScanNowCommand);
        Logs.AttachCommands(RefreshHistoryCommand, ExportReportCommand);
        Settings.AttachCommands(SaveSettingsCommand, ReloadSettingsCommand);

        StatusMessage = "Ready to analyze system health.";
        CurrentStage = "Idle";
        MonitoringStateText = "Loading monitoring settings.";
        UpdateSharedStatus();

        _ = InitializeAsync();
    }

    public DashboardViewModel Dashboard { get; }
    public RepairCenterViewModel RepairCenter { get; }
    public LogsViewModel Logs { get; }
    public SettingsViewModel Settings { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanNowCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyRecommendedRepairsCommand))]
    private bool isBusy;

    [ObservableProperty]
    private string statusMessage = string.Empty;

    [ObservableProperty]
    private string currentStage = string.Empty;

    [ObservableProperty]
    private double scanProgress;

    [ObservableProperty]
    private string monitoringStateText = string.Empty;

    private string ElevationStateText => _elevationService.IsElevated ? "Elevated" : "Standard User";

    private bool CanScan() => !IsBusy;

    private bool CanApplyRecommendedRepairs() => !IsBusy && RepairCenter.RecommendedRepairs.Count > 0;

    [RelayCommand(CanExecute = nameof(CanScan))]
    private async Task ScanNowAsync()
    {
        await RunScanAsync(
            persistToHistory: true,
            sourceLabel: "Manual",
            statusPrefix: "Starting full system scan.");
    }

    [RelayCommand]
    private async Task RefreshHistoryAsync()
    {
        await LoadHistoryAsync();
        StatusMessage = "Action history refreshed.";
        UpdateSharedStatus();
    }

    [RelayCommand]
    private async Task ExportReportAsync()
    {
        try
        {
            if (_latestReport is null)
            {
                StatusMessage = "No scan report is available yet. Run a scan first.";
                UpdateSharedStatus();
                return;
            }

            var reportPath = await _reportExportService.ExportHtmlAsync(
                _latestReport,
                Logs.ActionHistory.ToList(),
                CancellationToken.None);

            StatusMessage = $"Report exported to {reportPath}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Report export failed: {ex.Message}";
        }

        UpdateSharedStatus();
    }

    [RelayCommand(CanExecute = nameof(CanApplyRecommendedRepairs))]
    private async Task ApplyRecommendedRepairsAsync()
    {
        IsBusy = true;
        UpdateSharedStatus();

        try
        {
            var queuedRepairs = RepairCenter.RecommendedRepairs.ToList();

            if (queuedRepairs.Any(repair => repair.RequiresElevation) && !_elevationService.IsElevated)
            {
                StatusMessage = "Protected repairs require administrator privileges. Requesting elevation.";
                UpdateSharedStatus();

                await _pendingRepairStore.SaveAsync(queuedRepairs, CancellationToken.None);
                var restarted = await _elevationService.TryRestartElevatedAsync("--repair-pending", CancellationToken.None);
                if (!restarted)
                {
                    await _pendingRepairStore.ClearAsync(CancellationToken.None);
                }

                StatusMessage = restarted
                    ? "Elevation prompt requested. Pending repairs will resume in the elevated instance."
                    : "Elevation request was canceled or unavailable.";
                UpdateSharedStatus();
                return;
            }

            await ExecuteRepairBatchAsync(queuedRepairs, clearPendingStore: true);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Repair failed: {ex.Message}";
            UpdateSharedStatus();
        }
        finally
        {
            IsBusy = false;
            UpdateSharedStatus();
            ScanNowCommand.NotifyCanExecuteChanged();
            ApplyRecommendedRepairsCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        try
        {
            var settings = Settings.BuildSettings();
            await _settingsService.SaveAsync(settings, CancellationToken.None);
            Settings.ApplySettings(_settingsService.Current);
            Settings.SettingsStatusMessage = $"Saved at {DateTimeOffset.Now:dd MMM yyyy HH:mm:ss}.";
            MonitoringStateText = BuildMonitoringStateText(_settingsService.Current);
            StatusMessage = "Settings saved.";
        }
        catch (Exception ex)
        {
            Settings.SettingsStatusMessage = $"Save failed: {ex.Message}";
            StatusMessage = $"Save failed: {ex.Message}";
        }

        UpdateSharedStatus();
    }

    [RelayCommand]
    private async Task ReloadSettingsAsync()
    {
        await LoadSettingsAsync();
        StatusMessage = "Settings reloaded.";
        UpdateSharedStatus();
    }

    private async Task InitializeAsync()
    {
        await LoadSettingsAsync();
        await LoadHistoryAsync();

        if (Program.LaunchArguments.Contains("--repair-pending", StringComparer.OrdinalIgnoreCase))
        {
            await ResumePendingRepairsAsync();
        }

        await RunScanAsync(
            persistToHistory: false,
            sourceLabel: "Startup",
            statusPrefix: "Collecting initial telemetry.");

        _ = MonitoringLoopAsync(_monitoringCts.Token);
        _ = TelemetryLoopAsync(_telemetryCts.Token);
    }

    private async Task MonitoringLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var settings = _settingsService.Current;
            if (!settings.EnableBackgroundMonitoring)
            {
                MonitoringStateText = "Auto monitor disabled by settings.";
                UpdateSharedStatus();
                await Task.Delay(TimeSpan.FromSeconds(30), cancellationToken);
                continue;
            }

            var interval = TimeSpan.FromMinutes(Math.Clamp(settings.MonitoringIntervalMinutes, 1, 120));
            MonitoringStateText = $"Auto monitor every {interval.TotalMinutes:0} minute(s)";
            UpdateSharedStatus();
            await Task.Delay(interval, cancellationToken);

            if (IsBusy)
            {
                MonitoringStateText = "Auto monitor skipped because a scan or repair is already running.";
                UpdateSharedStatus();
                continue;
            }

            await RunScanAsync(
                persistToHistory: false,
                sourceLabel: "Background",
                statusPrefix: "Background monitor is refreshing telemetry.");

            MonitoringStateText = $"Last automatic refresh: {DateTimeOffset.Now.ToString("dd MMM yyyy HH:mm", CultureInfo.InvariantCulture)}";
            UpdateSharedStatus();
        }
    }

    private async Task TelemetryLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var settings = _settingsService.Current;
            var interval = TimeSpan.FromSeconds(Math.Clamp(settings.LiveTelemetryIntervalSeconds, 3, 300));

            try
            {
                var snapshot = await _liveTelemetryService.ReadSnapshotAsync(cancellationToken);
                Dashboard.AppendTelemetry(snapshot);

                var alerts = _alertingService.Evaluate(snapshot, settings);
                if (alerts.Count > 0)
                {
                    Dashboard.AddAlerts(alerts);
                    await LogAlertsAsync(alerts);
                    StatusMessage = alerts[0].Title;
                    UpdateSharedStatus();
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
            }

            await Task.Delay(interval, cancellationToken);
        }
    }

    private async Task RunScanAsync(bool persistToHistory, string sourceLabel, string statusPrefix)
    {
        IsBusy = true;
        StatusMessage = statusPrefix;
        ScanProgress = 0;
        CurrentStage = "Scan";
        UpdateSharedStatus();

        var progress = new Progress<ScanProgressUpdate>(
            update =>
            {
                CurrentStage = update.Stage;
                StatusMessage = update.Message;
                ScanProgress = update.Percent ?? ScanProgress;
                UpdateSharedStatus();
            });

        try
        {
            var report = await _scanCoordinator.RunFullScanAsync(progress, CancellationToken.None);
            ApplyReport(report);

            if (persistToHistory)
            {
                var logEntries = CreateScanLogEntries(report, sourceLabel);
                await _logStore.AppendAsync(logEntries, CancellationToken.None);
                await LoadHistoryAsync();
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Scan failed: {ex.Message}";
            UpdateSharedStatus();
        }
        finally
        {
            IsBusy = false;
            ScanNowCommand.NotifyCanExecuteChanged();
            ApplyRecommendedRepairsCommand.NotifyCanExecuteChanged();
            UpdateSharedStatus();
        }
    }

    private async Task LoadHistoryAsync()
    {
        var entries = await _logStore.LoadAsync(CancellationToken.None);
        Logs.ReplaceHistory(entries);
    }

    private async Task LoadSettingsAsync()
    {
        var settings = await _settingsService.LoadAsync(CancellationToken.None);
        Settings.ApplySettings(settings);
        Settings.SettingsStatusMessage = "Settings loaded.";
        MonitoringStateText = BuildMonitoringStateText(settings);
        UpdateSharedStatus();
    }

    private void ApplyReport(SystemScanReport report)
    {
        _latestReport = report;
        Dashboard.ApplyReport(report);
        RepairCenter.ApplyReport(report);

        StatusMessage = report.Issues.Count == 0
            ? "Scan complete. No material issues detected."
            : $"Scan complete. {report.Issues.Count} issues detected.";

        UpdateSharedStatus();
        ApplyRecommendedRepairsCommand.NotifyCanExecuteChanged();
    }

    private static IReadOnlyList<DiagnosticLogEntry> CreateScanLogEntries(SystemScanReport report, string sourceLabel)
    {
        var entries = new List<DiagnosticLogEntry>
        {
            new()
            {
                Timestamp = DateTimeOffset.Now,
                Category = "Scan",
                Summary = $"{sourceLabel} system scan completed",
                Details = $"Health score: {report.HealthScore} | {report.CriticalIssueCount} critical | {report.WarningIssueCount} warning",
                Outcome = report.Issues.Count == 0 ? "Healthy" : $"{report.Issues.Count} issues found"
            }
        };

        entries.AddRange(
            report.Issues.Select(
                issue => new DiagnosticLogEntry
                {
                    Timestamp = DateTimeOffset.Now,
                    Category = issue.Source,
                    Summary = issue.Title,
                    Details = issue.Description,
                    Outcome = issue.Severity.ToString()
                }));

        return entries;
    }

    private async Task ResumePendingRepairsAsync()
    {
        var pendingRepairs = await _pendingRepairStore.LoadAsync(CancellationToken.None);
        if (pendingRepairs.Count == 0)
        {
            StatusMessage = "No pending repair session was found.";
            UpdateSharedStatus();
            return;
        }

        RepairCenter.ApplyPendingRepairs(pendingRepairs);
        StatusMessage = "Pending repair session restored. Applying queued actions.";
        UpdateSharedStatus();
        await ExecuteRepairBatchAsync(pendingRepairs, clearPendingStore: true);
    }

    private async Task ExecuteRepairBatchAsync(IReadOnlyList<RepairRecommendation> repairs, bool clearPendingStore)
    {
        var progress = new Progress<ScanProgressUpdate>(
            update =>
            {
                CurrentStage = update.Stage;
                StatusMessage = update.Message;
                ScanProgress = update.Percent ?? ScanProgress;
                UpdateSharedStatus();
            });

        var repairResults = await _autoRepairService.ApplyRepairsAsync(repairs, progress, CancellationToken.None);

        var logs = repairResults.Select(
            result => new DiagnosticLogEntry
            {
                Timestamp = result.Timestamp,
                Category = "Repair",
                Summary = result.ActionType.ToString(),
                Details = string.Join(
                    Environment.NewLine,
                    new[] { result.Target ?? "System scope", result.Output }.Where(value => !string.IsNullOrWhiteSpace(value))),
                Outcome = result.Success ? "Completed" : $"Failed: {result.Message}"
            });

        await _logStore.AppendAsync(logs, CancellationToken.None);

        if (clearPendingStore)
        {
            await _pendingRepairStore.ClearAsync(CancellationToken.None);
        }

        RepairCenter.ClearRepairQueue();
        await LoadHistoryAsync();

        StatusMessage = repairResults.All(result => result.Success)
            ? "Recommended repairs completed."
            : "Some repairs failed. Review the action history.";

        UpdateSharedStatus();
    }

    private void UpdateSharedStatus()
    {
        Dashboard.UpdateStatus(CurrentStage, ElevationStateText, MonitoringStateText);
        RepairCenter.UpdateStatus(CurrentStage, StatusMessage, ElevationStateText);
    }

    private static string BuildMonitoringStateText(SystemGuardianSettings settings)
    {
        return settings.EnableBackgroundMonitoring
            ? $"Auto monitor every {Math.Clamp(settings.MonitoringIntervalMinutes, 1, 120)} minute(s)"
            : "Auto monitor disabled by settings.";
    }

    private async Task LogAlertsAsync(IReadOnlyList<AlertNotification> alerts)
    {
        var entries = alerts.Select(
            alert => new DiagnosticLogEntry
            {
                Timestamp = alert.Timestamp,
                Category = "Alert",
                Summary = alert.Title,
                Details = alert.Message,
                Outcome = alert.Severity.ToString()
            });

        await _logStore.AppendAsync(entries, CancellationToken.None);
        await LoadHistoryAsync();
    }
}
