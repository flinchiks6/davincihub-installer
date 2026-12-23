using System.IO.Compression;
using System.IO.Hashing;
using System.Security.Cryptography;
using System.Text;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Logging;
using DavinciHub.Core.Profiles;
using DavinciHub.Core.Releases;

namespace DavinciHub.Core.Archives;

/// <summary>
/// Verifies a firmware ZIP without writing anything to disk: structure, paths, required files, CRC, SHA-256,
/// device compatibility and free space. The archive is treated as data; nothing inside it is executed.
/// </summary>
public sealed class ArchiveVerifier(string workDirectory)
{
    public const long SpaceReserve = 512L << 20;
    private const int MaxEntries = 1000;
    private const long MaxChecksumFile = 1 << 20;
    private const int BufferSize = 1 << 20;

    public Task<VerificationReport> VerifyAsync(string zipPath, DistroProfile profile, IReadOnlyList<ReleaseInfo> knownReleases,
        SessionLog log, Action<CheckResult>? onCheck, IProgress<double>? progress, CancellationToken ct) =>
        Task.Run(() => Verify(zipPath, profile, knownReleases, log, onCheck, progress, ct), ct);

    private VerificationReport Verify(string zipPath, DistroProfile profile, IReadOnlyList<ReleaseInfo> knownReleases,
        SessionLog log, Action<CheckResult>? onCheck, IProgress<double>? progress, CancellationToken ct)
    {
        var checks = new CheckList(result =>
        {
            LogResult(log, result);
            onCheck?.Invoke(result);
        });
        var stage = log.Stage(Loc.T($"Проверка архива {Path.GetFileName(zipPath)} для {profile.Name}", $"Verifying {Path.GetFileName(zipPath)} for {profile.Name}"));
        var file = new FileInfo(zipPath);
        var images = new List<VerifiedImage>();

        VerificationReport Finish()
        {
            var valid = checks.AllAcceptable && profile.Archive.Files.Where(f => f.Required).All(f => images.Any(i => i.Name == f.Name));
            if (valid) stage.Succeeded(Loc.T("Архив проверен, ошибок нет", "The archive is verified, no errors"));
            else stage.Failed(Loc.T("архив не прошёл проверку, установка невозможна", "the archive failed verification, installation is not possible"));
            return new VerificationReport(profile.Id, file.FullName, file.Exists ? file.Length : 0, file.Exists ? file.LastWriteTimeUtc : default, checks.Items.ToArray(), images, valid);
        }

        var zipTitle = Loc.T("Структура ZIP", "ZIP structure");
        try
        {
            // Holding the file open without write sharing keeps it unchanged during the check on Windows.
            using var stream = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize);
            ZipArchive zip;
            try
            {
                zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
                _ = zip.Entries.Count;
            }
            catch (InvalidDataException e)
            {
                checks.Set("zip", zipTitle, CheckStatus.Failed, Loc.T($"Файл повреждён или не является ZIP: {e.Message}", $"The file is damaged or not a ZIP: {e.Message}"));
                return Finish();
            }

            using (zip)
            {
                var entries = zip.Entries.Where(e => !ZipPaths.IsDirectory(e)).ToArray();
                if (!CheckStructure(zip, entries, zipTitle, checks)) return Finish();

                var located = LocateFiles(entries, profile, checks);
                var sums = ReadChecksums(entries, profile, located, checks);
                CheckSpace(located.Values.Sum(e => e.Length), checks);
                if (checks.HasFailures) return Finish();

                ReadContents(entries, profile, located, sums, checks, images, progress, log, ct);
            }

            if (!checks.HasFailures) CheckOrigin(stream, file.Length, knownReleases, checks, ct);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            checks.Set("zip", zipTitle, CheckStatus.Failed, Loc.T($"Файл не читается: {e.Message}", $"The file cannot be read: {e.Message}"));
        }
        return Finish();
    }

    private static bool CheckStructure(ZipArchive zip, ZipArchiveEntry[] entries, string title, CheckList checks)
    {
        if (entries.Length is 0 or > MaxEntries)
        {
            checks.Set("zip", title, CheckStatus.Failed, Loc.T($"Недопустимое число файлов: {entries.Length}", $"Unacceptable number of files: {entries.Length}"));
            return false;
        }
        checks.Set("zip", title, CheckStatus.Passed, Loc.T($"Файлов в архиве: {entries.Length}", $"Files in the archive: {entries.Length}"));

        var pathTitle = Loc.T("Безопасность путей", "Path safety");
        var bad = zip.Entries.FirstOrDefault(e => !ZipPaths.IsSafe(e.FullName) || ZipPaths.IsSpecial(e));
        var duplicate = zip.Entries.GroupBy(e => e.FullName, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        var encrypted = zip.Entries.FirstOrDefault(e => e.IsEncrypted);
        var problem = bad is not null ? Loc.T($"Опасная запись: {Printable(bad.FullName)}", $"Unsafe entry: {Printable(bad.FullName)}")
            : duplicate is not null ? Loc.T($"Повторяющаяся запись: {Printable(duplicate.Key)}", $"Duplicate entry: {Printable(duplicate.Key)}")
            : encrypted is not null ? Loc.T($"Зашифрованная запись: {Printable(encrypted.FullName)}", $"Encrypted entry: {Printable(encrypted.FullName)}")
            : null;
        checks.Set("paths", pathTitle, problem is null ? CheckStatus.Passed : CheckStatus.Failed,
            problem ?? Loc.T("Выхода за пределы каталога и ссылок нет", "No path traversal, no links"));
        return problem is null;
    }

    private static string Printable(string name) =>
        new(name.Take(120).Select(c => char.IsControl(c) ? '?' : c).ToArray());

    private static Dictionary<string, ZipArchiveEntry> LocateFiles(ZipArchiveEntry[] entries, DistroProfile profile, CheckList checks)
    {
        var located = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        foreach (var file in profile.Archive.Files)
        {
            var id = "file:" + file.Name;
            var (entry, ambiguous) = Find(entries, file.Name);
            if (ambiguous)
                checks.Set(id, file.Name, CheckStatus.Failed, Loc.T("Найдено несколько файлов с этим именем", "Several files have this name"));
            else if (entry is null && file.Required)
                checks.Set(id, file.Name, CheckStatus.Failed, Loc.T("Обязательный файл отсутствует", "A required file is missing"));
            else if (entry is null)
                checks.Set(id, file.Name, CheckStatus.Passed, Loc.T("Необязательный файл, в архиве его нет", "Optional file, not in the archive"));
            else if (entry.Length == 0)
                checks.Set(id, file.Name, CheckStatus.Failed, Loc.T("Файл пуст", "The file is empty"));
            else if (entry.Length > (long)file.MaxSizeMiB << 20)
                checks.Set(id, file.Name, CheckStatus.Failed, Loc.T($"Неправдоподобный размер: {Format.Bytes(entry.Length)}", $"Implausible size: {Format.Bytes(entry.Length)}"));
            else
            {
                located[file.Name] = entry;
                checks.Set(id, file.Name, CheckStatus.Passed, Format.Bytes(entry.Length));
            }
        }
        return located;
    }

    /// <summary>Releases keep the images at the root of the archive. A single copy in a subdirectory is accepted too.</summary>
    private static (ZipArchiveEntry? Entry, bool Ambiguous) Find(ZipArchiveEntry[] entries, string name)
    {
        var root = entries.FirstOrDefault(e => e.FullName == name);
        if (root is not null) return (root, false);
        var nested = entries.Where(e => e.FullName.EndsWith("/" + name, StringComparison.Ordinal) && !e.FullName.StartsWith("__MACOSX/", StringComparison.Ordinal)).ToArray();
        return nested.Length switch { 0 => (null, false), 1 => (nested[0], false), _ => (null, true) };
    }

    /// <summary>Returns expected hashes keyed by the entry's full name, or null when the archive has no usable list.</summary>
    private static Dictionary<string, string>? ReadChecksums(ZipArchiveEntry[] entries, DistroProfile profile, Dictionary<string, ZipArchiveEntry> located, CheckList checks)
    {
        var rules = profile.Archive.Checksums;
        const string id = "sums";
        var (entry, ambiguous) = Find(entries, rules.File);
        if (ambiguous || entry is null)
        {
            var status = ambiguous || rules.Required ? CheckStatus.Failed : CheckStatus.Warning;
            checks.Set(id, rules.File, status, ambiguous ? Loc.T("Найдено несколько файлов с этим именем", "Several files have this name")
                : rules.Required ? Loc.T("Обязательный файл отсутствует", "A required file is missing")
                : Loc.T("Файла нет в релизе, сверить SHA-256 не с чем", "Not provided by the release, SHA-256 cannot be compared"));
            return null;
        }

        try
        {
            if (entry.Length > MaxChecksumFile) throw new InstallerException(Loc.T("Файл слишком велик", "The file is too large"));
            using var memory = new MemoryStream();
            using (var stream = entry.Open()) CopyLimited(stream, memory, MaxChecksumFile);

            var directory = entry.FullName[..^rules.File.Length];
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            var optional = profile.Archive.Files.Where(f => !f.Required).Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
            foreach (var (name, hash) in Sha256Sums.Parse(Encoding.UTF8.GetString(memory.ToArray())))
            {
                var fullName = directory + name;
                if (entries.Any(e => e.FullName == fullName)) result[fullName] = hash;
                else if (!optional.Contains(name))
                    throw new InstallerException(Loc.T($"В архиве нет файла из списка: {name}", $"A listed file is missing from the archive: {name}"));
            }
            var unlisted = located.Where(l => !result.ContainsKey(l.Value.FullName)).Select(l => l.Key).ToArray();
            if (unlisted.Length > 0)
                throw new InstallerException(Loc.T($"Нет контрольной суммы для: {string.Join(", ", unlisted)}", $"No checksum for: {string.Join(", ", unlisted)}"));

            checks.Set(id, rules.File, CheckStatus.Passed, Loc.T($"Контрольных сумм: {result.Count}", $"Checksums: {result.Count}"));
            return result;
        }
        catch (Exception e) when (e is InstallerException or InvalidDataException)
        {
            checks.Set(id, rules.File, CheckStatus.Failed, e.Message);
            return null;
        }
    }

    private static void CopyLimited(Stream source, Stream target, long limit)
    {
        var buffer = new byte[8192];
        long total = 0;
        int read;
        while ((read = source.Read(buffer)) > 0)
        {
            total += read;
            if (total > limit) throw new InvalidDataException(Loc.T("Файл больше заявленного размера", "The file is larger than declared"));
            target.Write(buffer, 0, read);
        }
    }

    private void CheckSpace(long imageBytes, CheckList checks)
    {
        var title = Loc.T("Свободное место для распаковки", "Free space for extraction");
        var needed = imageBytes + SpaceReserve;
        var free = DiskSpace.GetFree(workDirectory);
        checks.Set("space", title, free >= needed ? CheckStatus.Passed : CheckStatus.Failed,
            Loc.T($"Нужно {Format.Bytes(needed)}, свободно {Format.Bytes(free)}", $"{Format.Bytes(needed)} needed, {Format.Bytes(free)} free"));
    }

    /// <summary>One streaming pass over every entry: proves it can be extracted, checks CRC and SHA-256, and inspects the images.</summary>
    private static void ReadContents(ZipArchiveEntry[] entries, DistroProfile profile, Dictionary<string, ZipArchiveEntry> located,
        Dictionary<string, string>? sums, CheckList checks, List<VerifiedImage> images, IProgress<double>? progress, SessionLog log, CancellationToken ct)
    {
        var integrityTitle = Loc.T("Распаковка и CRC", "Extraction and CRC");
        checks.Set("integrity", integrityTitle, CheckStatus.Running, Loc.T("Чтение содержимого…", "Reading the contents…"));
        var hashedNames = entries.Where(e => located.ContainsValue(e) || sums?.ContainsKey(e.FullName) == true).ToArray();
        foreach (var entry in hashedNames) checks.Set("sha:" + entry.FullName, "SHA-256 " + entry.FullName, CheckStatus.Pending);
        var compatibleTitle = Loc.T($"Совместимость с {profile.Compatibility.DeviceName} ({string.Join(", ", profile.Compatibility.Products)})",
            $"Compatibility with {profile.Compatibility.DeviceName} ({string.Join(", ", profile.Compatibility.Products)})");
        checks.Set("compatibility", compatibleTitle, CheckStatus.Pending);

        var total = Math.Max(1.0, entries.Sum(e => (double)e.Length));
        double done = 0;
        var buffer = new byte[BufferSize];
        var incompatible = new List<string>();
        var suspicious = new List<string>();

        foreach (var entry in entries)
        {
            ct.ThrowIfCancellationRequested();
            var rules = profile.Archive.Files.FirstOrDefault(f => located.TryGetValue(f.Name, out var e) && ReferenceEquals(e, entry));
            var hashed = hashedNames.Contains(entry);
            if (hashed) checks.Set("sha:" + entry.FullName, "SHA-256 " + entry.FullName, CheckStatus.Running);

            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var crc = new Crc32();
            var inspector = new ImageInspector(rules is null ? [] : rules.MustContain.Concat(rules.ShouldContain).Distinct());
            long length = 0;
            try
            {
                using var stream = entry.Open();
                int read;
                while ((read = stream.Read(buffer)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    length += read;
                    if (length > entry.Length) throw new InvalidDataException(Loc.T("данных больше, чем заявлено", "more data than declared"));
                    var data = buffer.AsSpan(0, read);
                    crc.Append(data);
                    if (hashed) sha.AppendData(data);
                    if (rules is not null) inspector.Append(data);
                    done += read;
                    progress?.Report(done / total);
                }
                if (length != entry.Length) throw new InvalidDataException(Loc.T("данных меньше, чем заявлено", "less data than declared"));
                if (crc.GetCurrentHashAsUInt32() != entry.Crc32) throw new InvalidDataException(Loc.T("не совпадает CRC32", "CRC32 mismatch"));
            }
            catch (Exception e) when (e is InvalidDataException or NotSupportedException or IOException)
            {
                checks.Set("integrity", integrityTitle, CheckStatus.Failed, $"{entry.FullName}: {e.Message}");
                foreach (var pending in checks.Items.Where(c => c.Status is CheckStatus.Pending or CheckStatus.Running).ToArray())
                    checks.Set(pending.Id, pending.Title, CheckStatus.Skipped);
                images.Clear();
                return;
            }

            if (hashed)
            {
                var actual = Convert.ToHexStringLower(sha.GetHashAndReset());
                var id = "sha:" + entry.FullName;
                var title = "SHA-256 " + entry.FullName;
                if (sums is null || !sums.TryGetValue(entry.FullName, out var expected))
                    checks.Set(id, title, CheckStatus.Warning, Loc.T($"{actual} (не с чем сравнить)", $"{actual} (nothing to compare with)"));
                else if (expected == actual)
                    checks.Set(id, title, CheckStatus.Passed, actual);
                else
                    checks.Set(id, title, CheckStatus.Failed, Loc.T($"Ожидалось {expected}, получено {actual}", $"Expected {expected}, got {actual}"));

                if (rules is not null) images.Add(new VerifiedImage(rules.Name, entry.FullName, length, inspector.ExpandedSize, actual));
            }

            if (rules is null) continue;
            log.Detail(Loc.T($"{rules.Name}: формат {inspector.Format?.ToString() ?? "не распознан"}, на разделе займёт {Format.Bytes(inspector.ExpandedSize)}",
                $"{rules.Name}: format {inspector.Format?.ToString() ?? "unknown"}, will occupy {Format.Bytes(inspector.ExpandedSize)} on the partition"));
            if (rules.Formats.Count > 0 && (inspector.Format is not { } format || !rules.Formats.Contains(format)))
                incompatible.Add(Loc.T($"{rules.Name}: неожиданный формат образа", $"{rules.Name}: unexpected image format"));
            incompatible.AddRange(rules.MustContain.Where(m => !inspector.Contains(m)).Select(m => Loc.T($"{rules.Name}: нет признака «{m}»", $"{rules.Name}: marker \"{m}\" not found")));
            suspicious.AddRange(rules.ShouldContain.Where(m => !inspector.Contains(m)).Select(m => Loc.T($"{rules.Name}: нет признака «{m}», возможно, это другой дистрибутив", $"{rules.Name}: marker \"{m}\" not found, this may be another distribution")));
        }

        checks.Set("integrity", integrityTitle, CheckStatus.Passed, Loc.T("Все файлы распаковываются, CRC совпадает", "Every file can be extracted, CRC matches"));
        checks.Set("compatibility", compatibleTitle,
            incompatible.Count > 0 ? CheckStatus.Failed : suspicious.Count > 0 ? CheckStatus.Warning : CheckStatus.Passed,
            incompatible.Count + suspicious.Count > 0
                ? string.Join("; ", incompatible.Concat(suspicious))
                : Loc.T("Образы собраны для этого устройства", "The images were built for this device"));
    }

    /// <summary>SHA256SUMS inside the ZIP proves integrity, not origin. The digest published by GitHub proves the origin.</summary>
    private static void CheckOrigin(FileStream stream, long length, IReadOnlyList<ReleaseInfo> knownReleases, CheckList checks, CancellationToken ct)
    {
        var title = Loc.T("Происхождение архива", "Archive origin");
        var candidates = knownReleases.Where(r => r.Asset.Sha256 is not null).ToArray();
        if (candidates.Length == 0)
        {
            checks.Set("origin", title, CheckStatus.Warning, Loc.T("Нет данных официальных релизов для сравнения", "No official release data to compare with"));
            return;
        }

        var match = candidates.Where(r => r.Asset.Size == length).ToArray();
        if (match.Length > 0)
        {
            checks.Set("origin", title, CheckStatus.Running);
            stream.Position = 0;
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[BufferSize];
            int read;
            while ((read = stream.Read(buffer)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                sha.AppendData(buffer, 0, read);
            }
            var actual = Convert.ToHexStringLower(sha.GetHashAndReset());
            if (match.FirstOrDefault(r => r.Asset.Sha256 == actual) is { } release)
            {
                checks.Set("origin", title, CheckStatus.Passed, Loc.T($"Совпадает с официальным релизом {release.Tag}", $"Matches the official release {release.Tag}"));
                return;
            }
        }
        checks.Set("origin", title, CheckStatus.Warning, Loc.T(
            "Не совпадает ни с одним официальным релизом. Продолжайте, только если доверяете источнику файла.",
            "Does not match any official release. Continue only if you trust where the file came from."));
    }

    private static void LogResult(SessionLog log, CheckResult check)
    {
        var text = check.Detail.Length > 0 ? $"{check.Title}: {check.Detail}" : check.Title;
        switch (check.Status)
        {
            case CheckStatus.Passed: log.Success(text); break;
            case CheckStatus.Warning: log.Warning(text); break;
            case CheckStatus.Failed: log.Error(text); break;
            case CheckStatus.Running: log.Detail(text); break;
        }
    }
}
