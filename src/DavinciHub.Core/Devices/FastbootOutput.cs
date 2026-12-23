using System.Globalization;
using System.Text.RegularExpressions;

namespace DavinciHub.Core.Devices;

/// <param name="HasAccess">False when the system lists the phone but does not allow opening it.</param>
public sealed record FastbootDevice(string Serial, bool HasAccess);

/// <summary>Interprets the text printed by the official fastboot client.</summary>
public static partial class FastbootOutput
{
    public static IReadOnlyList<FastbootDevice> ParseDevices(IEnumerable<string> lines)
    {
        var devices = new List<FastbootDevice>();
        foreach (var line in lines)
        {
            if (line.StartsWith("no permissions", StringComparison.OrdinalIgnoreCase))
            {
                devices.Add(new FastbootDevice("", false));
                continue;
            }
            var match = DeviceLine().Match(line);
            if (match.Success) devices.Add(new FastbootDevice(match.Groups["serial"].Value, true));
        }
        return devices;
    }

    /// <summary>Reads "name: value", with or without the "(bootloader)" prefix. Unknown variables give null.</summary>
    public static string? ParseVariable(IEnumerable<string> lines, string name)
    {
        foreach (var raw in lines)
        {
            var line = raw.StartsWith("(bootloader)", StringComparison.Ordinal) ? raw["(bootloader)".Length..].Trim() : raw.Trim();
            if (!line.StartsWith(name + ":", StringComparison.Ordinal)) continue;
            var value = line[(name.Length + 1)..].Trim();
            return value.Length > 0 ? value : null;
        }
        return null;
    }

    /// <summary>The bootloader reports sizes in hexadecimal, with or without the 0x prefix.</summary>
    public static long? ParseSize(string? value)
    {
        if (value is null) return null;
        var digits = value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? value[2..] : value;
        return long.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var size) && size > 0 ? size : null;
    }

    /// <summary>Without a device the client waits forever.</summary>
    public static bool IsWaiting(string line) => line.StartsWith("< waiting for", StringComparison.Ordinal);

    /// <summary>
    /// Since version 35 the client asks every device for its "super" partition before flashing. Mi 9T has none, so the
    /// bootloader refuses, the client prints FAILED and carries on. This is the only failure that does not stop the process.
    /// </summary>
    public static bool IsHarmlessFailure(string line) =>
        line.StartsWith("Fetching super", StringComparison.Ordinal) || line.StartsWith("Failed to fetch first", StringComparison.Ordinal);

    public static bool IsFailure(string line) =>
        !IsHarmlessFailure(line) &&
        (line.Contains("FAILED", StringComparison.Ordinal) ||
         line.StartsWith("fastboot: error", StringComparison.OrdinalIgnoreCase) ||
         line.StartsWith("error:", StringComparison.OrdinalIgnoreCase));

    public static bool IsConfirmation(string line) => Okay().IsMatch(line);

    /// <summary>Fraction of a flash command that is complete, or null when the line says nothing about it.</summary>
    public static double? ParseProgress(string line, ref int part, ref int parts)
    {
        var done = Okay().IsMatch(line);
        var sending = Sending().Match(line);
        if (sending.Success)
        {
            part = sending.Groups["part"].Success ? int.Parse(sending.Groups["part"].Value, CultureInfo.InvariantCulture) : 1;
            parts = sending.Groups["parts"].Success ? int.Parse(sending.Groups["parts"].Value, CultureInfo.InvariantCulture) : 1;
            if (part < 1 || parts < part) (part, parts) = (1, 1);
            return (part - 1 + (done ? 0.5 : 0)) / parts;
        }
        if (line.StartsWith("Writing", StringComparison.Ordinal) && parts > 0)
            return (part - (done ? 0 : 0.5)) / parts;
        return null;
    }

    [GeneratedRegex(@"^(?<serial>\S+)\s+fastbootd?\s*$")]
    private static partial Regex DeviceLine();

    [GeneratedRegex(@"\bOKAY\b")]
    private static partial Regex Okay();

    [GeneratedRegex(@"^Sending (?:sparse )?'[^']+'(?: (?<part>\d+)/(?<parts>\d+))?")]
    private static partial Regex Sending();
}
