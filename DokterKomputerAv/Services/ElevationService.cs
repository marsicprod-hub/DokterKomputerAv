using System.Diagnostics;
using System.Security.Principal;
using SystemGuardian.Contracts;

namespace SystemGuardian.Services;

public sealed class ElevationService : IElevationService
{
    public bool IsElevated
    {
        get
        {
            if (!OperatingSystem.IsWindows())
            {
                return string.Equals(Environment.UserName, "root", StringComparison.OrdinalIgnoreCase);
            }

            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }
    }

    public Task<bool> TryRestartElevatedAsync(string arguments, CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
        {
            return Task.FromResult(false);
        }

        try
        {
            var executablePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(executablePath))
            {
                return Task.FromResult(false);
            }

            Process.Start(
                new ProcessStartInfo(executablePath, arguments)
                {
                    UseShellExecute = true,
                    Verb = "runas"
                });

            return Task.FromResult(true);
        }
        catch
        {
            return Task.FromResult(false);
        }
    }
}
