using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Globalization;
using SystemGuardian.Models;

namespace SystemGuardian.ViewModels;

public partial class RepairCenterViewModel : ViewModelBase
{
    public RepairCenterViewModel()
    {
        RecommendedRepairs = new ObservableCollection<RepairRecommendation>();
        InstalledApplications = new ObservableCollection<InstalledApplicationInfo>();
        CurrentStage = "Idle";
        StatusMessage = "No repair actions queued.";
        ElevationStateText = "Standard User";
    }

    public ObservableCollection<RepairRecommendation> RecommendedRepairs { get; }
    public ObservableCollection<InstalledApplicationInfo> InstalledApplications { get; }

    [ObservableProperty]
    private string currentStage = string.Empty;

    [ObservableProperty]
    private string statusMessage = string.Empty;

    [ObservableProperty]
    private string elevationStateText = string.Empty;

    public string PendingRepairCountText => RecommendedRepairs.Count.ToString(CultureInfo.InvariantCulture);

    public IAsyncRelayCommand? ApplyRecommendedRepairsCommand { get; private set; }
    public IAsyncRelayCommand? ScanNowCommand { get; private set; }

    public void AttachCommands(IAsyncRelayCommand applyRecommendedRepairsCommand, IAsyncRelayCommand scanNowCommand)
    {
        ApplyRecommendedRepairsCommand = applyRecommendedRepairsCommand;
        ScanNowCommand = scanNowCommand;
        OnPropertyChanged(nameof(ApplyRecommendedRepairsCommand));
        OnPropertyChanged(nameof(ScanNowCommand));
    }

    public void UpdateStatus(string stage, string statusMessage, string elevationState)
    {
        CurrentStage = stage;
        StatusMessage = statusMessage;
        ElevationStateText = elevationState;
    }

    public void ApplyReport(SystemScanReport report)
    {
        ReplaceCollection(RecommendedRepairs, report.RecommendedRepairs);
        ReplaceCollection(InstalledApplications, report.Applications.InstalledApplications);
        OnPropertyChanged(nameof(PendingRepairCountText));
    }

    public void ApplyPendingRepairs(IReadOnlyList<RepairRecommendation> repairs)
    {
        ReplaceCollection(RecommendedRepairs, repairs);
        OnPropertyChanged(nameof(PendingRepairCountText));
    }

    public void ClearRepairQueue()
    {
        RecommendedRepairs.Clear();
        OnPropertyChanged(nameof(PendingRepairCountText));
    }

    private static void ReplaceCollection<T>(ObservableCollection<T> target, IEnumerable<T> source)
    {
        target.Clear();
        foreach (var item in source)
        {
            target.Add(item);
        }
    }
}
