using System.Text.RegularExpressions;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Processes;

namespace DavinciHub.Core.Devices;

public sealed record FastbootCommandResult(bool Succeeded, string Error);

/// <summary>The only place that starts fastboot. Every write addresses one serial number.</summary>
public sealed partial class FastbootClient(IProcessRunner runner, PlatformTools tools)
{
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(15);

    public PlatformTools Tools => tools;
    public string? ExecutablePath => tools.Find("fastboot");

    public async Task<string?> GetVersionAsync(CancellationToken ct)
    {
        var result = await RunAsync(["--version"], new ProcessOptions { Timeout = QueryTimeout }, ct);
        var match = Version().Match(result.Text);
        return result.Succeeded && match.Success ? match.Groups[1].Value : null;
    }

    /// <summary>Commands from the list that this fastboot build does not document.</summary>
    public async Task<IReadOnlyList<string>> FindMissingCommandsAsync(IEnumerable<string> commands, CancellationToken ct)
    {
        var help = (await RunAsync(["help"], new ProcessOptions { Timeout = QueryTimeout }, ct)).Text;
        return commands.Where(c => !Regex.IsMatch(help, $@"(?m)^\s*{Regex.Escape(c)}\b")).ToArray();
    }

    public async Task<IReadOnlyList<FastbootDevice>> ListDevicesAsync(CancellationToken ct)
    {
        var result = await RunAsync(["devices"], new ProcessOptions { Timeout = QueryTimeout }, ct);
        if (!result.Succeeded)
            throw new InstallerException(Loc.T($"fastboot devices завершился с ошибкой: {result.Text}", $"fastboot devices failed: {result.Text}"));
        return FastbootOutput.ParseDevices(result.Lines);
    }

    public async Task<string?> GetVariableAsync(string serial, string name, CancellationToken ct, Action<string>? onLine = null)
    {
        var result = await RunAsync(["-s", RequireSerial(serial), "getvar", name],
            new ProcessOptions { Timeout = QueryTimeout, AbortWhen = FastbootOutput.IsWaiting, OnLine = onLine }, ct);
        if (result.Aborted || result.TimedOut) throw DeviceLost(serial);
        return FastbootOutput.ParseVariable(result.Lines, name);
    }

    public Task<FastbootCommandResult> FlashAsync(string serial, string partition, string imagePath, Action<string>? onLine, Action<string>? onPartialLine) =>
        WriteAsync(serial, ["flash", partition, imagePath], onLine, onPartialLine);

    public Task<FastbootCommandResult> EraseAsync(string serial, string partition, Action<string>? onLine, Action<string>? onPartialLine) =>
        WriteAsync(serial, ["erase", partition], onLine, onPartialLine);

    public Task<FastbootCommandResult> RebootAsync(string serial, Action<string>? onLine) =>
        WriteAsync(serial, ["reboot"], onLine, null, requireConfirmation: false);

    /// <summary>
    /// Runs a command that changes the phone. It takes no cancellation token and has no time limit:
    /// interrupting fastboot in the middle of a transfer leaves the partition half-written.
    /// </summary>
    private async Task<FastbootCommandResult> WriteAsync(string serial, IReadOnlyList<string> command, Action<string>? onLine, Action<string>? onPartialLine, bool requireConfirmation = true)
    {
        var result = await RunAsync(["-s", RequireSerial(serial), .. command],
            new ProcessOptions { OnLine = onLine, OnPartialLine = onPartialLine, AbortWhen = FastbootOutput.IsWaiting }, CancellationToken.None);

        if (result.Aborted) return new FastbootCommandResult(false, DeviceLost(serial).Message);
        if (result.ExitCode != 0)
            return new FastbootCommandResult(false, Loc.T($"fastboot завершился с кодом {result.ExitCode}. {LastFailure(result)}", $"fastboot exited with code {result.ExitCode}. {LastFailure(result)}").Trim());
        if (result.Lines.Any(FastbootOutput.IsFailure))
            return new FastbootCommandResult(false, LastFailure(result));
        // Exit code 0 alone is not proof: the bootloader must have confirmed the operation.
        if (requireConfirmation && !result.Lines.Any(FastbootOutput.IsConfirmation))
            return new FastbootCommandResult(false, Loc.T("загрузчик не подтвердил операцию (нет OKAY)", "the bootloader did not confirm the operation (no OKAY)"));
        return new FastbootCommandResult(true, "");
    }

    /// <summary>The line with FAILED carries the bootloader's reason; "fastboot: error: Command failed" only follows it.</summary>
    private static string LastFailure(ProcessResult result) =>
        result.Lines.LastOrDefault(l => FastbootOutput.IsFailure(l) && l.Contains("FAILED", StringComparison.Ordinal)) ?? result.Lines.LastOrDefault(FastbootOutput.IsFailure) ?? result.Lines.LastOrDefault(l => !FastbootOutput.IsHarmlessFailure(l)) ?? "";

    private Task<ProcessResult> RunAsync(IReadOnlyList<string> arguments, ProcessOptions options, CancellationToken ct) =>
        runner.RunAsync(tools.Require("fastboot"), arguments, options, ct);

    /// <summary>An empty serial would make fastboot pick any connected device.</summary>
    private static string RequireSerial(string serial) =>
        !string.IsNullOrWhiteSpace(serial) && !serial.StartsWith('-') ? serial : throw new InstallerException(Loc.T("Серийный номер устройства неизвестен.", "The device serial number is unknown."));

    private static InstallerException DeviceLost(string serial) => new(Loc.T(
        $"Связь с устройством {serial} потеряна. Проверьте кабель.", $"The connection to device {serial} was lost. Check the cable."));

    [GeneratedRegex(@"fastboot version (\S+)")]
    private static partial Regex Version();
}
