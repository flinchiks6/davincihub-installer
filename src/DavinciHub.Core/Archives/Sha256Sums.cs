using DavinciHub.Core.Infrastructure;

namespace DavinciHub.Core.Archives;

/// <summary>Parser for the output format of <c>sha256sum</c>.</summary>
public static class Sha256Sums
{
    public static IReadOnlyDictionary<string, string> Parse(string text)
    {
        var sums = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim('\r', ' ', '\t', '\uFEFF');
            if (line.Length == 0 || line.StartsWith('#')) continue;

            var separator = line.IndexOfAny([' ', '\t']);
            if (separator != 64 || !line.AsSpan(0, 64).ContainsOnlyHex())
                throw new InstallerException(Loc.T($"Некорректная строка в файле контрольных сумм: «{Shorten(line)}»", $"Invalid line in the checksum file: \"{Shorten(line)}\""));

            var name = line[64..].TrimStart(' ', '\t');
            if (name.StartsWith('*')) name = name[1..];
            if (name.StartsWith("./", StringComparison.Ordinal)) name = name[2..];
            if (!ZipPaths.IsSafe(name))
                throw new InstallerException(Loc.T($"Опасный путь в файле контрольных сумм: «{Shorten(name)}»", $"Unsafe path in the checksum file: \"{Shorten(name)}\""));

            var hash = line[..64].ToLowerInvariant();
            if (sums.TryGetValue(name, out var other) && other != hash)
                throw new InstallerException(Loc.T($"Две разные контрольные суммы для {name}", $"Two different checksums for {name}"));
            sums[name] = hash;
        }
        if (sums.Count == 0)
            throw new InstallerException(Loc.T("Файл контрольных сумм пуст", "The checksum file is empty"));
        return sums;
    }

    private static bool ContainsOnlyHex(this ReadOnlySpan<char> text)
    {
        foreach (var c in text)
            if (!char.IsAsciiHexDigit(c)) return false;
        return true;
    }

    private static string Shorten(string text) => text.Length <= 80 ? text : text[..80] + "…";
}
