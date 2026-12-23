using System.IO.Compression;
using System.Security.Cryptography;
using DavinciHub.Core.Infrastructure;

namespace DavinciHub.Core.Archives;

/// <summary>Extracts only verified images, under fixed names, and hashes them again so that a ZIP swapped after the check is caught.</summary>
public static class ImageExtractor
{
    public static Task<IReadOnlyDictionary<string, string>> ExtractAsync(VerificationReport report, IReadOnlyCollection<string> imageNames,
        string directory, IProgress<double>? progress, CancellationToken ct) =>
        Task.Run(() => Extract(report, imageNames, directory, progress, ct), ct);

    private static IReadOnlyDictionary<string, string> Extract(VerificationReport report, IReadOnlyCollection<string> imageNames,
        string directory, IProgress<double>? progress, CancellationToken ct)
    {
        if (!report.IsValid) throw new InstallerException(Loc.T("Архив не проверен.", "The archive is not verified."));

        var images = report.Images.Where(i => imageNames.Contains(i.Name)).ToArray();
        var needed = images.Sum(i => i.Length) + ArchiveVerifier.SpaceReserve;
        var free = DiskSpace.GetFree(directory);
        if (free < needed)
            throw new InstallerException(Loc.T($"Недостаточно места для распаковки: нужно {Format.Bytes(needed)}, свободно {Format.Bytes(free)}.",
                $"Not enough space for extraction: {Format.Bytes(needed)} needed, {Format.Bytes(free)} free."));

        Directory.CreateDirectory(directory);
        var root = Path.GetFullPath(directory);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var total = Math.Max(1.0, images.Sum(i => (double)i.Length));
        double done = 0;
        var buffer = new byte[1 << 20];

        using var zip = ZipFile.OpenRead(report.ZipPath);
        foreach (var image in images)
        {
            // The name comes from the profile, but the resulting path is checked anyway.
            var target = Path.GetFullPath(Path.Combine(root, image.Name));
            if (Path.GetDirectoryName(target) != root) throw new InstallerException($"Unsafe path: {image.Name}");

            var entry = zip.GetEntry(image.EntryName) ?? throw Changed(image.Name);
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using (var source = entry.Open())
            using (var file = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 20))
            {
                long length = 0;
                int read;
                while ((read = source.Read(buffer)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    length += read;
                    if (length > image.Length) throw Changed(image.Name);
                    file.Write(buffer, 0, read);
                    sha.AppendData(buffer, 0, read);
                    done += read;
                    progress?.Report(done / total);
                }
            }
            if (Convert.ToHexStringLower(sha.GetHashAndReset()) != image.Sha256) throw Changed(image.Name);
            result[image.Name] = target;
        }
        return result;
    }

    private static InstallerException Changed(string image) => new(Loc.T(
        $"{image} изменился после проверки архива. Проверьте архив заново.", $"{image} changed after the archive was verified. Verify the archive again."));
}
