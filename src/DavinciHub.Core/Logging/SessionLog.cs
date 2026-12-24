using System.Diagnostics;
using System.Globalization;
using System.Text;
using DavinciHub.Core.Infrastructure;

namespace DavinciHub.Core.Logging;

public enum LogLevel { Info, Success, Warning, Error }

/// <param name="IsDetail">Shown only in the expanded log. Warnings and errors are never details.</param>
public sealed record LogEntry(DateTimeOffset Time, LogLevel Level, string Message, bool IsDetail)
{
    public string TimeText => Time.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);

    public string LevelText => Level switch
    {
        LogLevel.Success => "SUCCESS",
        LogLevel.Warning => "WARNING",
        LogLevel.Error => "ERROR",
        _ => "INFO"
    };

    public override string ToString() => $"{TimeText}  {LevelText,-7}  {Message}";
}

/// <summary>Thread-safe log of one application session. Every entry is written to disk immediately, so a crash cannot lose it.</summary>
public sealed class SessionLog : IDisposable
{
    private readonly Lock _gate = new();
    private readonly List<LogEntry> _entries = [];
    private StreamWriter? _writer;

    public SessionLog(string? directory = null)
    {
        if (directory is not null) StartFile(directory);
    }

    public string? FilePath { get; private set; }

    public event Action<LogEntry>? EntryAdded;

    /// <summary>Starts writing to a new file in the directory. Entries logged before are written first.</summary>
    public void StartFile(string directory)
    {
        try
        {
            lock (_gate)
            {
                if (_writer is not null) return;
                Directory.CreateDirectory(directory);
                FilePath = Path.Combine(directory, $"davincihub-{DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}.txt");
                _writer = new StreamWriter(new FileStream(FilePath, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false)) { AutoFlush = true };
                _writer.WriteLine(Header());
                foreach (var entry in _entries) _writer.WriteLine(entry);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            FilePath = null;
            Write(LogLevel.Warning, Loc.T($"Журнал не сохраняется на диск: {e.Message}", $"The log is not being saved to disk: {e.Message}"));
        }
    }

    /// <summary>Stops writing to disk. The file written so far is kept, and the log stays complete in memory.</summary>
    public void StopFile()
    {
        lock (_gate)
        {
            _writer?.Dispose();
            _writer = null;
            FilePath = null;
        }
    }

    public void Info(string message) => Write(LogLevel.Info, message);
    public void Detail(string message) => Write(LogLevel.Info, message, true);
    public void Success(string message) => Write(LogLevel.Success, message);
    public void Warning(string message) => Write(LogLevel.Warning, message);
    public void Error(string message) => Write(LogLevel.Error, message);

    public void Write(LogLevel level, string message, bool detail = false)
    {
        var entry = new LogEntry(DateTimeOffset.Now, level, message, detail && level == LogLevel.Info);
        lock (_gate)
        {
            _entries.Add(entry);
            try
            {
                _writer?.WriteLine(entry);
            }
            catch (IOException)
            {
                // A full disk must not break the installation; the entry stays in memory and on screen.
                _writer = null;
                FilePath = null;
            }
            EntryAdded?.Invoke(entry);
        }
    }

    /// <summary>Logs the start of a stage; the returned handle logs its duration.</summary>
    public StageTimer Stage(string name)
    {
        Info(name + "…");
        return new StageTimer(this, name);
    }

    public IReadOnlyList<LogEntry> Snapshot()
    {
        lock (_gate) return _entries.ToArray();
    }

    public string ToText()
    {
        var text = new StringBuilder(Header()).AppendLine();
        foreach (var entry in Snapshot()) text.AppendLine(entry.ToString());
        return text.ToString();
    }

    private static string Header() =>
        $"DavinciHUB Installer {AppInfo.Version} | {System.Runtime.InteropServices.RuntimeInformation.OSDescription} | " +
        $"{System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier} | {DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture)}";

    public void Dispose()
    {
        lock (_gate)
        {
            _writer?.Dispose();
            _writer = null;
        }
    }
}

public sealed class StageTimer(SessionLog log, string name)
{
    private readonly Stopwatch _watch = Stopwatch.StartNew();

    public TimeSpan Elapsed => _watch.Elapsed;

    public void Succeeded(string? result = null) =>
        log.Success($"{result ?? name} · {Format.Duration(_watch.Elapsed)}");

    public void Failed(string reason) =>
        log.Error($"{name}: {reason} · {Format.Duration(_watch.Elapsed)}");
}
