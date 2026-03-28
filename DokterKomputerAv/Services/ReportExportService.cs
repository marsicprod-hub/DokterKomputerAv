using System.Net;
using System.Text;
using SystemGuardian.Contracts;
using SystemGuardian.Models;

namespace SystemGuardian.Services;

public sealed class ReportExportService : IReportExportService
{
    public async Task<string> ExportHtmlAsync(
        SystemScanReport report,
        IReadOnlyList<DiagnosticLogEntry> history,
        CancellationToken cancellationToken)
    {
        var reportsRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "SystemGuardian",
            "Reports");

        Directory.CreateDirectory(reportsRoot);

        var fileName = $"systemguardian-report-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.html";
        var filePath = Path.Combine(reportsRoot, fileName);
        var html = BuildHtml(report, history);

        await File.WriteAllTextAsync(filePath, html, Encoding.UTF8, cancellationToken);
        return filePath;
    }

    private static string BuildHtml(SystemScanReport report, IReadOnlyList<DiagnosticLogEntry> history)
    {
        var builder = new StringBuilder();

        builder.AppendLine("<!DOCTYPE html>");
        builder.AppendLine("<html lang=\"en\">");
        builder.AppendLine("<head>");
        builder.AppendLine("<meta charset=\"utf-8\">");
        builder.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        builder.AppendLine("<title>SystemGuardian Report</title>");
        builder.AppendLine("<style>");
        builder.AppendLine("body{font-family:Segoe UI,Arial,sans-serif;background:#07111d;color:#e6edf5;margin:0;padding:24px;}");
        builder.AppendLine(".shell{max-width:1200px;margin:0 auto;}");
        builder.AppendLine(".hero,.card{background:#11243a;border-radius:18px;padding:20px;box-shadow:0 16px 40px rgba(0,0,0,.18);}");
        builder.AppendLine(".hero{margin-bottom:18px;}");
        builder.AppendLine(".grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:18px;margin-bottom:18px;}");
        builder.AppendLine(".triple{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:18px;margin-bottom:18px;}");
        builder.AppendLine("h1,h2,h3{margin:0 0 10px;}");
        builder.AppendLine("h1{font-size:32px;}h2{font-size:22px;}h3{font-size:16px;color:#8eb6d8;}");
        builder.AppendLine(".metric{font-size:28px;font-weight:700;color:#8ed1fc;}");
        builder.AppendLine(".muted{color:#9db7cf;}");
        builder.AppendLine(".issue,.log,.item{background:#0c1b2d;border-radius:14px;padding:14px;margin-top:10px;}");
        builder.AppendLine(".critical{border-left:4px solid #ff6b6b;}.warning{border-left:4px solid #ffd166;}.info{border-left:4px solid #8ed1fc;}");
        builder.AppendLine("table{width:100%;border-collapse:collapse;}th,td{text-align:left;padding:10px;border-bottom:1px solid rgba(255,255,255,.08);vertical-align:top;}");
        builder.AppendLine("@media(max-width:980px){.grid,.triple{grid-template-columns:1fr;}}");
        builder.AppendLine("</style>");
        builder.AppendLine("</head>");
        builder.AppendLine("<body><div class=\"shell\">");

        builder.AppendLine("<section class=\"hero\">");
        builder.AppendLine($"<h1>SystemGuardian Report</h1>");
        builder.AppendLine($"<p class=\"muted\">Generated {Encode(DateTimeOffset.Now.ToString("dd MMM yyyy HH:mm:ss"))}</p>");
        builder.AppendLine("<div class=\"triple\">");
        builder.AppendLine(MetricCard("Health Score", report.HealthScore.ToString()));
        builder.AppendLine(MetricCard("Critical Issues", report.CriticalIssueCount.ToString()));
        builder.AppendLine(MetricCard("Warnings", report.WarningIssueCount.ToString()));
        builder.AppendLine("</div>");
        builder.AppendLine("</section>");

        builder.AppendLine("<section class=\"grid\">");
        builder.AppendLine("<div class=\"card\">");
        builder.AppendLine("<h2>System Overview</h2>");
        builder.AppendLine($"<div class=\"item\"><h3>Device</h3><div>{Encode(report.Specs.DeviceName)}</div></div>");
        builder.AppendLine($"<div class=\"item\"><h3>CPU</h3><div>{Encode(report.Specs.CpuName)}</div></div>");
        builder.AppendLine($"<div class=\"item\"><h3>Memory</h3><div>{Encode(report.Specs.TotalMemory)}</div></div>");
        builder.AppendLine($"<div class=\"item\"><h3>OS</h3><div>{Encode(report.Specs.OperatingSystem)}</div></div>");
        builder.AppendLine("</div>");

        builder.AppendLine("<div class=\"card\">");
        builder.AppendLine("<h2>Live Scan Summary</h2>");
        var cpuTempText = report.Hardware.CpuTemperatureCelsius is null
            ? "Unavailable"
            : report.Hardware.CpuTemperatureCelsius.Value.ToString("0.0") + " C";
        var cpuLoadText = report.Hardware.CpuLoadPercent.ToString("0.0") + "%";
        var memoryUsageText = report.Hardware.MemoryUsagePercent.ToString("0.0") + "%";
        var smartText = report.Hardware.DiskSmartHealthy?.ToString() ?? "Unavailable";
        builder.AppendLine($"<div class=\"item\"><h3>CPU Temperature</h3><div>{Encode(cpuTempText)}</div></div>");
        builder.AppendLine($"<div class=\"item\"><h3>CPU Load</h3><div>{Encode(cpuLoadText)}</div></div>");
        builder.AppendLine($"<div class=\"item\"><h3>Memory Usage</h3><div>{Encode(memoryUsageText)}</div></div>");
        builder.AppendLine($"<div class=\"item\"><h3>SMART</h3><div>{Encode(smartText)}</div></div>");
        builder.AppendLine("</div>");
        builder.AppendLine("</section>");

        builder.AppendLine("<section class=\"card\" style=\"margin-bottom:18px;\">");
        builder.AppendLine("<h2>Issues</h2>");
        if (report.Issues.Count == 0)
        {
            builder.AppendLine("<div class=\"item\">No issues detected.</div>");
        }
        else
        {
            foreach (var issue in report.Issues)
            {
                builder.AppendLine($"<div class=\"issue {issue.Severity.ToString().ToLowerInvariant()}\">");
                builder.AppendLine($"<strong>{Encode(issue.Title)}</strong>");
                builder.AppendLine($"<div class=\"muted\">{Encode(issue.Source)} | {Encode(issue.Severity.ToString())}</div>");
                builder.AppendLine($"<div>{Encode(issue.Description)}</div>");
                builder.AppendLine("</div>");
            }
        }
        builder.AppendLine("</section>");

        builder.AppendLine("<section class=\"grid\">");
        builder.AppendLine("<div class=\"card\">");
        builder.AppendLine("<h2>Recommended Repairs</h2>");
        if (report.RecommendedRepairs.Count == 0)
        {
            builder.AppendLine("<div class=\"item\">No repairs queued.</div>");
        }
        else
        {
            foreach (var repair in report.RecommendedRepairs)
            {
                var repairTarget = repair.Target ?? "System scope";
                builder.AppendLine("<div class=\"item\">");
                builder.AppendLine($"<strong>{Encode(repair.Title)}</strong>");
                builder.AppendLine($"<div class=\"muted\">{Encode(repair.ActionType.ToString())} | Elevated: {Encode(repair.RequiresElevation.ToString())}</div>");
                builder.AppendLine($"<div>{Encode(repair.Description)}</div>");
                builder.AppendLine($"<div class=\"muted\">Target: {Encode(repairTarget)}</div>");
                builder.AppendLine("</div>");
            }
        }
        builder.AppendLine("</div>");

        builder.AppendLine("<div class=\"card\">");
        builder.AppendLine("<h2>Drive Health</h2>");
        builder.AppendLine("<table><thead><tr><th>Drive</th><th>Interface</th><th>Summary</th></tr></thead><tbody>");
        foreach (var drive in report.Hardware.Drives)
        {
            builder.AppendLine("<tr>");
            builder.AppendLine($"<td>{Encode(drive.DeviceId)}</td>");
            builder.AppendLine($"<td>{Encode(drive.InterfaceType)}</td>");
            builder.AppendLine($"<td>{Encode(drive.HealthSummary)}</td>");
            builder.AppendLine("</tr>");
        }
        builder.AppendLine("</tbody></table>");
        builder.AppendLine("</div>");
        builder.AppendLine("</section>");

        builder.AppendLine("<section class=\"grid\">");
        builder.AppendLine("<div class=\"card\">");
        builder.AppendLine("<h2>Critical Services</h2>");
        builder.AppendLine("<table><thead><tr><th>Service</th><th>Status</th><th>Healthy</th></tr></thead><tbody>");
        foreach (var service in report.OperatingSystem.ServiceHealth)
        {
            builder.AppendLine("<tr>");
            builder.AppendLine($"<td>{Encode(service.DisplayName)}</td>");
            builder.AppendLine($"<td>{Encode(service.Status)}</td>");
            builder.AppendLine($"<td>{Encode(service.IsHealthy.ToString())}</td>");
            builder.AppendLine("</tr>");
        }
        builder.AppendLine("</tbody></table>");
        builder.AppendLine("</div>");

        builder.AppendLine("<div class=\"card\">");
        builder.AppendLine("<h2>Top Processes</h2>");
        builder.AppendLine("<table><thead><tr><th>Name</th><th>Memory</th><th>CPU</th><th>PID</th></tr></thead><tbody>");
        foreach (var process in report.Applications.TopProcesses)
        {
            builder.AppendLine("<tr>");
            builder.AppendLine($"<td>{Encode(process.ProcessName)}</td>");
            builder.AppendLine($"<td>{Encode(process.MemoryMegabytes.ToString("0"))} MB</td>");
            builder.AppendLine($"<td>{Encode(process.CpuPercent.ToString("0.0"))}%</td>");
            builder.AppendLine($"<td>{Encode(process.ProcessId.ToString())}</td>");
            builder.AppendLine("</tr>");
        }
        builder.AppendLine("</tbody></table>");
        builder.AppendLine("</div>");
        builder.AppendLine("</section>");

        builder.AppendLine("<section class=\"card\">");
        builder.AppendLine("<h2>Recent Action History</h2>");
        foreach (var entry in history.Take(30))
        {
            builder.AppendLine("<div class=\"log\">");
            builder.AppendLine($"<strong>{Encode(entry.Summary)}</strong>");
            builder.AppendLine($"<div class=\"muted\">{Encode(entry.Timestamp.ToString("dd MMM yyyy HH:mm:ss"))} | {Encode(entry.Category)}</div>");
            builder.AppendLine($"<div>{Encode(entry.Details)}</div>");
            builder.AppendLine($"<div class=\"muted\">{Encode(entry.Outcome)}</div>");
            builder.AppendLine("</div>");
        }
        builder.AppendLine("</section>");

        builder.AppendLine("</div></body></html>");
        return builder.ToString();
    }

    private static string MetricCard(string title, string value)
    {
        return $"<div class=\"card\"><h3>{Encode(title)}</h3><div class=\"metric\">{Encode(value)}</div></div>";
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
