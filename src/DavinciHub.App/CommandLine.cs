using System.Text;
using DavinciHub.App.Services;
using DavinciHub.Core.Archives;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Releases;

namespace DavinciHub.App;

/// <summary>
/// Read-only commands for diagnostics and for testing the published executable. There is deliberately no command that
/// writes to a phone. The Windows build has no console, so "--output FILE" is available everywhere.
/// </summary>
internal static class CommandLine
{
    private const string Usage = """
        DavinciHUB-Installer                                   start the application
        DavinciHUB-Installer --version                         print the version
        DavinciHUB-Installer --self-check [--online]           check profiles and platform tools; --online also reads releases
        DavinciHUB-Installer --verify FILE.zip --system ID     verify a system archive
        Add --output FILE to write the result to a file.
        """;

    public static bool TryRun(string[] args, out int exitCode)
    {
        exitCode = 0;
        if (args.Length == 0) return false;

        var output = new StringBuilder();
        try
        {
            exitCode = args[0] switch
            {
                "--version" => Print(output, AppInfo.Version),
                "--help" or "-h" => Print(output, Usage),
                "--self-check" => SelfCheckAsync(output, args.Contains("--online")).GetAwaiter().GetResult(),
                "--verify" => VerifyAsync(output, args).GetAwaiter().GetResult(),
                _ => Print(output, Usage, 2)
            };
        }
        catch (Exception e)
        {
            output.AppendLine(e.ToString());
            exitCode = 1;
        }

        var text = output.ToString();
        if (Option(args, "--output") is { } file) File.WriteAllText(file, text);
        else Console.Write(text);
        return true;
    }

    private static int Print(StringBuilder output, string text, int code = 0)
    {
        output.AppendLine(text);
        return code;
    }

    private static string? Option(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static async Task<int> SelfCheckAsync(StringBuilder output, bool online)
    {
        using var services = AppServices.CreateDefault();
        var healthy = services.Catalog.Errors.Count == 0 && services.Catalog.Profiles.Count > 0;
        output.AppendLine($"version: {AppInfo.Version}");
        foreach (var error in services.Catalog.Errors) output.AppendLine($"profile error: {error.Directory}: {error.Message}");
        foreach (var profile in services.Catalog.Profiles)
        {
            output.AppendLine($"profile: {profile.Id}, scenario {profile.Scenario.Status}, steps {profile.Scenario.Steps.Count}");
            if (!online) continue;
            var lookup = await services.Releases.FindAsync(profile, CancellationToken.None);
            output.AppendLine(lookup.Latest is { } release
                ? $"  release: {release.Tag} | {release.PublishedAt:yyyy-MM-dd} | {release.Asset.Name} | {release.Asset.Size} bytes | sha256 {release.Asset.Sha256}"
                : $"  release: {lookup.Status} | {lookup.Message}");
        }
        output.AppendLine($"fastboot: {services.Fastboot.ExecutablePath ?? "not found"}");
        if (services.Fastboot.ExecutablePath is null) return 1;
        output.AppendLine($"fastboot version: {await services.Fastboot.GetVersionAsync(CancellationToken.None)}");
        output.AppendLine($"adb: {services.Tools.Find("adb") ?? "not found"}");
        output.AppendLine($"connection: {(await services.Monitor.PollAsync(CancellationToken.None)).Kind}");
        output.AppendLine(healthy ? "result: ok" : "result: failed");
        return healthy ? 0 : 1;
    }

    private static async Task<int> VerifyAsync(StringBuilder output, string[] args)
    {
        using var services = AppServices.CreateDefault();
        var id = Option(args, "--system") ?? Option(args, "--distro"); // --distro: the name used before 2.0
        var profile = services.Catalog.Profiles.FirstOrDefault(p => p.Id == id);
        if (args.Length < 2 || profile is null) return Print(output, Usage, 2);

        var lookup = await services.Releases.FindAsync(profile, CancellationToken.None);
        var report = await services.Verifier.VerifyAsync(args[1], profile, lookup.Known, services.Log, null, null, CancellationToken.None);
        foreach (var check in report.Checks.Where(c => c.Status is not CheckStatus.Running))
            output.AppendLine($"{check.Status,-8} {check.Title}: {check.Detail}");
        output.AppendLine(report.IsValid ? "result: ok" : "result: failed");
        return report.IsValid ? 0 : 1;
    }
}
