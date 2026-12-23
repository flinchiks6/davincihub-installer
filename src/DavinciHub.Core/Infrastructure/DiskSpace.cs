namespace DavinciHub.Core.Infrastructure;

public static class DiskSpace
{
    /// <summary>Free bytes available to the current user on the volume that holds (or will hold) the directory.</summary>
    public static long GetFree(string directory)
    {
        var path = Path.GetFullPath(directory);
        while (!Directory.Exists(path))
            path = Path.GetDirectoryName(path) ?? throw new DirectoryNotFoundException(directory);
        return new DriveInfo(path).AvailableFreeSpace;
    }
}
