using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using SystemGuardian.Models;

namespace SystemGuardian.ViewModels;

public partial class LogsViewModel : ViewModelBase
{
    public LogsViewModel()
    {
        ActionHistory = new ObservableCollection<DiagnosticLogEntry>();
    }

    public ObservableCollection<DiagnosticLogEntry> ActionHistory { get; }

    public IAsyncRelayCommand? RefreshHistoryCommand { get; private set; }
    public IAsyncRelayCommand? ExportReportCommand { get; private set; }

    public void AttachCommands(IAsyncRelayCommand refreshHistoryCommand, IAsyncRelayCommand exportReportCommand)
    {
        RefreshHistoryCommand = refreshHistoryCommand;
        ExportReportCommand = exportReportCommand;
        OnPropertyChanged(nameof(RefreshHistoryCommand));
        OnPropertyChanged(nameof(ExportReportCommand));
    }

    public void ReplaceHistory(IEnumerable<DiagnosticLogEntry> entries)
    {
        ActionHistory.Clear();
        foreach (var entry in entries)
        {
            ActionHistory.Add(entry);
        }
    }
}
