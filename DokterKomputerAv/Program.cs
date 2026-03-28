using Avalonia;
using Microsoft.Extensions.Hosting;
using System;

namespace SystemGuardian;

internal sealed class Program
{
    public static IReadOnlyList<string> LaunchArguments { get; private set; } = Array.Empty<string>();
    public static IHost AppHost { get; } = CreateHostBuilder().Build();

    [STAThread]
    public static void Main(string[] args)
    {
        LaunchArguments = args;
        AppHost.Start();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        AppHost.StopAsync().GetAwaiter().GetResult();
        AppHost.Dispose();
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

    private static IHostBuilder CreateHostBuilder()
        => Host.CreateDefaultBuilder()
            .ConfigureServices((_, services) => services.AddSystemGuardian());
}
