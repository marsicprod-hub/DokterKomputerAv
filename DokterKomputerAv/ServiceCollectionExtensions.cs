using Microsoft.Extensions.DependencyInjection;
using SystemGuardian.Contracts;
using SystemGuardian.Services;
using SystemGuardian.ViewModels;
using SystemGuardian.Views;

namespace SystemGuardian;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSystemGuardian(this IServiceCollection services)
    {
        services.AddSingleton<ISystemOverviewService, SystemOverviewService>();
        services.AddSingleton<IHardwareScannerService, HardwareScannerService>();
        services.AddSingleton<ILiveTelemetryService, LiveTelemetryService>();
        services.AddSingleton<IAlertingService, AlertingService>();
        services.AddSingleton<IOSDiagnosticsService, OsDiagnosticsService>();
        services.AddSingleton<IApplicationHealthService, ApplicationHealthService>();
        services.AddSingleton<ISystemCommandRunner, ProcessCommandRunner>();
        services.AddSingleton<IElevationService, ElevationService>();
        services.AddSingleton<IAutoRepairService, AutoRepairService>();
        services.AddSingleton<ILogStore, JsonLogStore>();
        services.AddSingleton<IPendingRepairStore, PendingRepairStore>();
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<IReportExportService, ReportExportService>();
        services.AddSingleton<IScanCoordinator, ScanCoordinator>();

        services.AddTransient<MainViewModel>();
        services.AddTransient<MainWindow>();

        return services;
    }
}
