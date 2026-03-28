using System.Text.Json;
using SystemGuardian.Contracts;
using SystemGuardian.Models;

namespace SystemGuardian.Services;

public sealed class JsonLogStore : ILogStore
{
    private const int MaxEntries = 1000;
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _logPath;

    public JsonLogStore()
    {
        var root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SystemGuardian");

        Directory.CreateDirectory(root);
        _logPath = Path.Combine(root, "history.json");
    }

    public async Task<IReadOnlyList<DiagnosticLogEntry>> LoadAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(_logPath))
            {
                return [];
            }

            await using var stream = File.OpenRead(_logPath);
            var entries = await JsonSerializer.DeserializeAsync<List<DiagnosticLogEntry>>(stream, SerializerOptions, cancellationToken);
            return entries ?? [];
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task AppendAsync(IEnumerable<DiagnosticLogEntry> entries, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            List<DiagnosticLogEntry> currentEntries;

            if (File.Exists(_logPath))
            {
                await using var readStream = File.OpenRead(_logPath);
                currentEntries = await JsonSerializer.DeserializeAsync<List<DiagnosticLogEntry>>(readStream, SerializerOptions, cancellationToken) ?? [];
            }
            else
            {
                currentEntries = [];
            }

            currentEntries.InsertRange(0, entries.OrderByDescending(entry => entry.Timestamp));
            currentEntries = currentEntries
                .OrderByDescending(entry => entry.Timestamp)
                .Take(MaxEntries)
                .ToList();

            await using var writeStream = File.Create(_logPath);
            await JsonSerializer.SerializeAsync(writeStream, currentEntries, SerializerOptions, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }
}
