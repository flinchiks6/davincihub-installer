using System.Text.RegularExpressions;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Processes;

namespace DavinciHub.Core.Devices;

public enum AdbState { Device, Recovery, Unauthorized, Offline, NoPermissions, Other }

public sealed record AdbDevice(string Serial, AdbState State);

/// <summary>Used only to recognise a phone that is still running Android and to reboot it into Fastboot on request.</summary>
public sealed partial class AdbClient(IProcessRunner runner, PlatformTools tools) : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);
    private bool _startedServer;

    public bool IsAvailable => tools.Find("adb") is not null;

    public async Task<string?> GetVersionAsync(CancellationToken ct)
    {
        var result = await RunAsync(["version"], ct);
        var match = Version().Match(result.Text);
        return result.Succeeded && match.Success ? match.Groups[1].Value : null;
    }

    public async Task<IReadOnlyList<AdbDevice>> ListDevicesAsync(CancellationToken ct)
    {
        var result = await RunAsync(["devices"], ct);
        if (result.Lines.Any(l => l.Contains("daemon started successfully", StringComparison.Ordinal))) _startedServer = true;
        return result.Succeeded ? ParseDevices(result.Lines) : [];
    }

    public static IReadOnlyList<AdbDevice> ParseDevices(IEnumerable<string> lines)
    {
        var devices = new List<AdbDevice>();
        foreach (var line in lines)
        {
            var match = DeviceLine().Match(line);
            if (!match.Success) continue;
            devices.Add(new AdbDevice(match.Groups["serial"].Value, match.Groups["state"].Value switch
            {
                "device" => AdbState.Device,
                "recovery" or "sideload" => AdbState.Recovery,
                "unauthorized" => AdbState.Unauthorized,
                "offline" => AdbState.Offline,
                var s when s.StartsWith("no permissions", StringComparison.Ordinal) => AdbState.NoPermissions,
                _ => AdbState.Other
            }));
        }
        return devices;
    }

    public async Task<string?> GetProductAsync(string serial, CancellationToken ct)
    {
        var result = await RunAsync(["-s", serial, "shell", "getprop", "ro.product.device"], ct);
        return result.Succeeded ? result.Lines.LastOrDefault(l => l.Length > 0) : null;
    }

    public async Task RebootToBootloaderAsync(string serial, CancellationToken ct)
    {
        var result = await RunAsync(["-s", serial, "reboot", "bootloader"], ct);
        if (!result.Succeeded)
            throw new InstallerException(Loc.T($"Не удалось перезагрузить телефон: {result.Text}", $"Could not reboot the phone: {result.Text}"));
    }

    private Task<ProcessResult> RunAsync(IReadOnlyList<string> arguments, CancellationToken ct) =>
        runner.RunAsync(tools.Require("adb"), arguments, new ProcessOptions { Timeout = Timeout }, ct);

    /// <summary>Stops the adb server only if this application started it; another program may be using the existing one.</summary>
    public void Dispose()
    {
        if (!_startedServer) return;
        _startedServer = false;
        try
        {
            Task.Run(() => RunAsync(["kill-server"], CancellationToken.None)).Wait(TimeSpan.FromSeconds(5));
        }
        catch (Exception e) when (e is AggregateException or InstallerException)
        {
            // The application is closing; a leftover adb server is harmless.
        }
    }

    [GeneratedRegex(@"(?m)^Version (\S+)")]
    private static partial Regex Version();

    [GeneratedRegex(@"^(?<serial>\S+)\s+(?<state>device|recovery|sideload|unauthorized|offline|bootloader|host|authorizing|connecting|no permissions.*)\s*$")]
    private static partial Regex DeviceLine();
}
