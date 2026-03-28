namespace SystemGuardian.Models;

public sealed record ScanProgressUpdate(string Stage, string Message, double? Percent = null);
