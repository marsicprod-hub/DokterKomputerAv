using Avalonia;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Globalization;
using SystemGuardian.Models;

namespace SystemGuardian.ViewModels;

public partial class DashboardViewModel : ViewModelBase
{
    private const int TelemetryCapacity = 32;
    private readonly Queue<LiveTelemetrySnapshot> _telemetryHistory = new();

    public DashboardViewModel()
    {
        CurrentIssues = new ObservableCollection<DiagnosticIssue>();
        HotProcesses = new ObservableCollection<ApplicationResourceEntry>();
        DriveHealth = new ObservableCollection<DriveHealthInfo>();
        CriticalServices = new ObservableCollection<ServiceHealthSnapshot>();
        ActiveAlerts = new ObservableCollection<AlertNotification>();
        CpuHistoryPoints = [];
        MemoryHistoryPoints = [];
        DiskHistoryPoints = [];

        CpuName = "Detecting";
        MemoryText = "Detecting";
        OperatingSystemText = "Detecting";
        CpuTemperatureText = "Waiting for scan";
        CpuLoadText = "Waiting for scan";
        MemoryPressureText = "Waiting for scan";
        AvailableMemoryText = "Waiting for scan";
        DiskSmartText = "Waiting for scan";
        TempUsageText = "Waiting for scan";
        ComponentStoreText = "Waiting for scan";
        CrashDumpText = "Waiting for scan";
        IssueSummaryText = "No scans yet";
        LastScanText = "No scans yet";
        ElevationStateText = "Standard User";
        LiveTelemetrySummaryText = "Awaiting live telemetry";
        LiveDiskLabelText = "Disk";
        ActiveAlertSummaryText = "No active telemetry alerts";
    }

    public ObservableCollection<DiagnosticIssue> CurrentIssues { get; }
    public ObservableCollection<ApplicationResourceEntry> HotProcesses { get; }
    public ObservableCollection<DriveHealthInfo> DriveHealth { get; }
    public ObservableCollection<ServiceHealthSnapshot> CriticalServices { get; }
    public ObservableCollection<AlertNotification> ActiveAlerts { get; }
    public AvaloniaList<Point> CpuHistoryPoints { get; }
    public AvaloniaList<Point> MemoryHistoryPoints { get; }
    public AvaloniaList<Point> DiskHistoryPoints { get; }

    [ObservableProperty]
    private int healthScore;

    [ObservableProperty]
    private string currentStage = "Idle";

    [ObservableProperty]
    private string cpuName = string.Empty;

    [ObservableProperty]
    private string memoryText = string.Empty;

    [ObservableProperty]
    private string operatingSystemText = string.Empty;

    [ObservableProperty]
    private string cpuTemperatureText = string.Empty;

    [ObservableProperty]
    private string cpuLoadText = string.Empty;

    [ObservableProperty]
    private string memoryPressureText = string.Empty;

    [ObservableProperty]
    private string availableMemoryText = string.Empty;

    [ObservableProperty]
    private string diskSmartText = string.Empty;

    [ObservableProperty]
    private string installedApplicationText = "0";

    [ObservableProperty]
    private string runningProcessText = "0";

    [ObservableProperty]
    private string tempUsageText = string.Empty;

    [ObservableProperty]
    private string componentStoreText = string.Empty;

    [ObservableProperty]
    private string crashDumpText = string.Empty;

    [ObservableProperty]
    private string issueSummaryText = string.Empty;

    [ObservableProperty]
    private string lastScanText = string.Empty;

    [ObservableProperty]
    private string elevationStateText = string.Empty;

    [ObservableProperty]
    private string monitoringStateText = "Auto monitor offline";

    [ObservableProperty]
    private string liveTelemetrySummaryText = string.Empty;

    [ObservableProperty]
    private string liveDiskLabelText = string.Empty;

    [ObservableProperty]
    private string activeAlertSummaryText = string.Empty;

    public IAsyncRelayCommand? ScanNowCommand { get; private set; }

    public void AttachCommands(IAsyncRelayCommand scanNowCommand)
    {
        ScanNowCommand = scanNowCommand;
        OnPropertyChanged(nameof(ScanNowCommand));
    }

    public void UpdateStatus(string stage, string elevationState, string monitoringState)
    {
        CurrentStage = stage;
        ElevationStateText = elevationState;
        MonitoringStateText = monitoringState;
    }

    public void ApplyReport(SystemScanReport report)
    {
        HealthScore = report.HealthScore;
        CpuName = report.Specs.CpuName;
        MemoryText = report.Specs.TotalMemory;
        OperatingSystemText = report.Specs.OperatingSystem;
        CpuTemperatureText = report.Hardware.CpuTemperatureCelsius is null
            ? "Sensor unavailable"
            : $"{report.Hardware.CpuTemperatureCelsius.Value.ToString("0.0", CultureInfo.InvariantCulture)} C";
        CpuLoadText = $"{report.Hardware.CpuLoadPercent.ToString("0.0", CultureInfo.InvariantCulture)}%";
        MemoryPressureText = $"{report.Hardware.MemoryUsagePercent.ToString("0.0", CultureInfo.InvariantCulture)}% in use";
        AvailableMemoryText = FormatBytes(report.Hardware.AvailablePhysicalMemoryBytes);
        DiskSmartText = report.Hardware.DiskSmartHealthy switch
        {
            true => "Healthy",
            false => "Failure predicted",
            null => "Unavailable"
        };
        InstalledApplicationText = report.Applications.InstalledApplicationCount.ToString(CultureInfo.InvariantCulture);
        RunningProcessText = report.Applications.RunningProcessCount.ToString(CultureInfo.InvariantCulture);
        TempUsageText = $"{FormatBytes(report.OperatingSystem.TemporaryFileBytes)} user temp / {FormatBytes(report.OperatingSystem.WindowsTemporaryFileBytes)} Windows temp";
        ComponentStoreText = report.OperatingSystem.ComponentStoreHealthy switch
        {
            true => "Healthy",
            false => "Repairable corruption detected",
            null when report.OperatingSystem.DismHealthCheckExecuted => "Unknown",
            _ => "Skipped until elevated"
        };
        CrashDumpText = $"{report.Applications.CrashDumpCount} dump(s), {report.Applications.OrphanedProcessCount} orphaned process(es)";
        IssueSummaryText = $"{report.CriticalIssueCount} critical / {report.WarningIssueCount} warning";
        LastScanText = DateTimeOffset.Now.ToString("dd MMM yyyy HH:mm", CultureInfo.InvariantCulture);

        ReplaceCollection(CurrentIssues, report.Issues.OrderByDescending(issue => issue.Severity));
        ReplaceCollection(HotProcesses, report.Applications.TopProcesses);
        ReplaceCollection(DriveHealth, report.Hardware.Drives);
        ReplaceCollection(CriticalServices, report.OperatingSystem.ServiceHealth);
    }

    public void AppendTelemetry(LiveTelemetrySnapshot snapshot)
    {
        _telemetryHistory.Enqueue(snapshot);
        while (_telemetryHistory.Count > TelemetryCapacity)
        {
            _telemetryHistory.Dequeue();
        }

        RebuildSparkline(CpuHistoryPoints, _telemetryHistory.Select(item => item.CpuLoadPercent));
        RebuildSparkline(MemoryHistoryPoints, _telemetryHistory.Select(item => item.MemoryUsagePercent));
        RebuildSparkline(DiskHistoryPoints, _telemetryHistory.Select(item => item.DiskUsagePercent));

        CpuLoadText = $"{snapshot.CpuLoadPercent:0.0}%";
        MemoryPressureText = $"{snapshot.MemoryUsagePercent:0.0}% in use";
        LiveDiskLabelText = snapshot.DiskLabel;
        LiveTelemetrySummaryText = $"Live: CPU {snapshot.CpuLoadPercent:0.0}% | RAM {snapshot.MemoryUsagePercent:0.0}% | {snapshot.DiskLabel} used {snapshot.DiskUsagePercent:0.0}%";
    }

    public void AddAlerts(IEnumerable<AlertNotification> alerts)
    {
        var list = alerts.ToList();
        if (list.Count == 0)
        {
            return;
        }

        foreach (var alert in list.OrderByDescending(item => item.Timestamp))
        {
            var existing = ActiveAlerts.FirstOrDefault(item => string.Equals(item.Key, alert.Key, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                ActiveAlerts.Remove(existing);
            }

            ActiveAlerts.Insert(0, alert);
        }

        while (ActiveAlerts.Count > 8)
        {
            ActiveAlerts.RemoveAt(ActiveAlerts.Count - 1);
        }

        ActiveAlertSummaryText = ActiveAlerts.Count == 0
            ? "No active telemetry alerts"
            : $"{ActiveAlerts.Count} active alert(s)";
    }

    private static void ReplaceCollection<T>(ObservableCollection<T> target, IEnumerable<T> source)
    {
        target.Clear();
        foreach (var item in source)
        {
            target.Add(item);
        }
    }

    private static void RebuildSparkline(AvaloniaList<Point> points, IEnumerable<double> values)
    {
        var list = values.ToList();
        points.Clear();

        if (list.Count == 0)
        {
            return;
        }

        const double width = 260;
        const double height = 64;
        var denominator = Math.Max(1, list.Count - 1);

        for (var i = 0; i < list.Count; i++)
        {
            var x = denominator == 0 ? width : width * i / denominator;
            var clamped = Math.Clamp(list[i], 0, 100);
            var y = height - ((clamped / 100d) * height);
            points.Add(new Point(x, y));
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
