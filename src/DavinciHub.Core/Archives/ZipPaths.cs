using System.IO.Compression;

namespace DavinciHub.Core.Archives;

internal static class ZipPaths
{
    private const int UnixTypeMask = 0xF000;
    private const int UnixSymlink = 0xA000;
    private const int UnixRegular = 0x8000;
    private const int UnixDirectory = 0x4000;

    /// <summary>False for anything that could leave the extraction directory on Linux or Windows.</summary>
    public static bool IsSafe(string name)
    {
        if (name.Length is 0 or > 1024) return false;
        if (name.Any(c => c is '\\' or ':' || char.IsControl(c))) return false;
        if (name.StartsWith('/')) return false;
        return name.TrimEnd('/').Split('/').All(part => part is not ("" or "." or ".."));
    }

    public static bool IsDirectory(ZipArchiveEntry entry) => entry.FullName.EndsWith('/');

    /// <summary>Symbolic links, devices and other special entries have no place in a firmware archive.</summary>
    public static bool IsSpecial(ZipArchiveEntry entry)
    {
        var type = (entry.ExternalAttributes >> 16) & UnixTypeMask;
        return type == UnixSymlink || type is not (0 or UnixRegular or UnixDirectory);
    }
}
