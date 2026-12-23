using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using DavinciHub.Core.Infrastructure;

namespace DavinciHub.Core.Processes;

public sealed record ProcessResult(int ExitCode, IReadOnlyList<string> Lines, bool TimedOut = false, bool Aborted = false)
{
    public bool Succeeded => ExitCode == 0 && !TimedOut && !Aborted;
    public string Text => string.Join('\n', Lines);
}

public sealed record ProcessOptions
{
    public Action<string>? OnLine { get; init; }

    /// <summary>Receives an unfinished line. Fastboot prints "Sending … " long before the final "OKAY".</summary>
    public Action<string>? OnPartialLine { get; init; }
    public TimeSpan? Timeout { get; init; }

    /// <summary>Stops the process as soon as a line matches.</summary>
    public Func<string, bool>? AbortWhen { get; init; }
}

public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, ProcessOptions? options = null, CancellationToken ct = default);
}

/// <summary>Runs a program with an argument list. No shell is involved, so nothing in a file name can become a command.</summary>
public sealed class ProcessRunner : IProcessRunner
{
    // A daemon started by adb may keep the inherited pipes open after adb itself has exited.
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(2);

    public async Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, ProcessOptions? options = null, CancellationToken ct = default)
    {
        options ??= new ProcessOptions();
        var start = new ProcessStartInfo(fileName)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false)
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = start };
        var lines = new List<string>();
        var gate = new Lock();
        var aborted = false;

        void Kill()
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception or NotSupportedException)
            {
                // The process has already exited.
            }
        }

        void Accept(string line)
        {
            lock (gate)
            {
                lines.Add(line);
                options.OnLine?.Invoke(line);
            }
            if (options.AbortWhen?.Invoke(line) == true)
            {
                aborted = true;
                Kill();
            }
        }

        try
        {
            process.Start();
        }
        catch (Win32Exception e)
        {
            throw new InstallerException(Loc.T($"Не удалось запустить {Path.GetFileName(fileName)}: {e.Message}", $"Could not start {Path.GetFileName(fileName)}: {e.Message}"), e);
        }

        var readers = Task.WhenAll(
            ReadAsync(process.StandardOutput, Accept, options.OnPartialLine),
            ReadAsync(process.StandardError, Accept, options.OnPartialLine));

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (options.Timeout is { } timeout) limit.CancelAfter(timeout);
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        process.Exited += (_, _) => exited.TrySetResult();
        process.EnableRaisingEvents = true;
        if (process.HasExited) exited.TrySetResult();

        var timedOut = false;
        await using (limit.Token.Register(Kill))
        {
            await exited.Task;
            timedOut = !ct.IsCancellationRequested && limit.IsCancellationRequested;
        }
        await Task.WhenAny(readers, Task.Delay(DrainTimeout, CancellationToken.None));
        ct.ThrowIfCancellationRequested();

        lock (gate) return new ProcessResult(process.ExitCode, lines.ToArray(), timedOut, aborted);
    }

    private static async Task ReadAsync(StreamReader reader, Action<string> onLine, Action<string>? onPartial)
    {
        var buffer = new char[4096];
        var line = new StringBuilder();
        while (true)
        {
            int read;
            try
            {
                read = await reader.ReadAsync(buffer);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                break;
            }
            if (read == 0) break;

            foreach (var c in buffer.AsSpan(0, read))
            {
                if (c is '\n' or '\r')
                {
                    if (line.Length > 0) onLine(line.ToString().TrimEnd());
                    line.Clear();
                }
                else line.Append(c);
            }
            if (line.Length > 0) onPartial?.Invoke(line.ToString().TrimEnd());
        }
        if (line.Length > 0) onLine(line.ToString().TrimEnd());
    }
}
