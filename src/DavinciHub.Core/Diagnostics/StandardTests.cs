using System.IO.Compression;
using System.Text;
using DavinciHub.Core.Archives;
using DavinciHub.Core.Devices;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Logging;
using DavinciHub.Core.Profiles;

namespace DavinciHub.Core.Diagnostics;

public sealed class AdbTest(AdbClient adb, PlatformTools tools) : DiagnosticTest
{
    public override string Id => "adb";
    public override DiagnosticGroup Group => DiagnosticGroup.Tools;
    public override string Title => "ADB";
    public override string Description => Loc.T("Нужен, чтобы узнать телефон с Android и перевести его в Fastboot", "Recognises a phone running Android and reboots it to Fastboot");
    public override bool UsesDevice => true;

    public override async Task<DiagnosticResult> RunAsync(DiagnosticContext context, IProgress<double>? progress, CancellationToken ct)
    {
        // Installation works without adb: Fastboot can be entered with the buttons of the phone.
        if (tools.Find("adb") is not { } path)
            return DiagnosticResult.Warning(Loc.T("adb не найден. Переводите телефон в Fastboot кнопками.", "adb was not found. Enter Fastboot with the buttons of the phone."));
        return await adb.GetVersionAsync(ct) is { } version
            ? DiagnosticResult.Passed($"adb {version} · {path}")
            : DiagnosticResult.Failed(Loc.T($"{path} не запускается", $"{path} does not start"));
    }
}

public sealed class FastbootTest(FastbootClient fastboot) : DiagnosticTest
{
    public override string Id => "fastboot";
    public override DiagnosticGroup Group => DiagnosticGroup.Tools;
    public override string Title => "Fastboot";
    public override string Description => Loc.T("Записывает образы на телефон", "Writes the images to the phone");
    public override bool UsesDevice => true;
    public override bool AppliesTo(OsProfile system) => system.Scenario.Method == InstallMethod.FastbootImages;

    public override async Task<DiagnosticResult> RunAsync(DiagnosticContext context, IProgress<double>? progress, CancellationToken ct)
    {
        if (fastboot.ExecutablePath is not { } path)
            return DiagnosticResult.Failed(Loc.T("fastboot не найден. Укажите папку Android Platform Tools в настройках.", "fastboot was not found. Select the Android Platform Tools directory in the settings."));
        if (await fastboot.GetVersionAsync(ct) is not { } version)
            return DiagnosticResult.Failed(Loc.T($"{path} не запускается", $"{path} does not start"));
        var missing = await fastboot.FindMissingCommandsAsync(DeviceInspector.RequiredCommands, ct);
        return missing.Count == 0
            ? DiagnosticResult.Passed($"fastboot {version} · {path}")
            : DiagnosticResult.Failed(Loc.T($"Этот fastboot не поддерживает: {string.Join(", ", missing)}", $"This fastboot does not support: {string.Join(", ", missing)}"));
    }
}

public sealed class ConnectionTest(FastbootClient fastboot, AdbClient adb) : DiagnosticTest
{
    public override string Id => "connection";
    public override DiagnosticGroup Group => DiagnosticGroup.Device;
    public override string Title => Loc.T("Подключение телефона", "Phone connection");
    public override string Description => Loc.T("Режим, модель и состояние загрузчика", "Mode, model and state of the bootloader");
    public override bool UsesDevice => true;

    public override async Task<DiagnosticResult> RunAsync(DiagnosticContext context, IProgress<double>? progress, CancellationToken ct)
    {
        // A monitor of its own reads everything anew instead of repeating what the window already shows.
        var state = await new DeviceMonitor(fastboot, adb).PollAsync(ct);
        var adapter = fastboot.Tools.Adapter;
        return state.Kind switch
        {
            ConnectionKind.Fastboot when state.Product is null || !context.System.Compatibility.Products.Contains(state.Product, StringComparer.Ordinal) =>
                DiagnosticResult.Failed(Loc.T($"Модель «{state.Product ?? "?"}» не подходит. Нужна {string.Join(", ", context.System.Compatibility.Products)}.",
                    $"Model \"{state.Product ?? "?"}\" is not supported. {string.Join(", ", context.System.Compatibility.Products)} is needed.")),
            ConnectionKind.Fastboot when state.Unlocked != true =>
                DiagnosticResult.Failed(Loc.T($"{state.Product}, {state.Serial}: загрузчик заблокирован. Разблокируйте его через Mi Unlock.", $"{state.Product}, {state.Serial}: the bootloader is locked. Unlock it with Mi Unlock.")),
            ConnectionKind.Fastboot => DiagnosticResult.Passed(Loc.T($"{state.Product}, {state.Serial}: Fastboot, загрузчик разблокирован", $"{state.Product}, {state.Serial}: Fastboot, bootloader unlocked")),
            ConnectionKind.Android => DiagnosticResult.Warning(Loc.T($"{state.Product ?? state.Serial}: запущен Android. Для установки нужен Fastboot.", $"{state.Product ?? state.Serial}: running Android. Installation needs Fastboot.")),
            ConnectionKind.AndroidUnauthorized => DiagnosticResult.Warning(Loc.T("Телефон ждёт разрешения отладки по USB.", "The phone is waiting for USB debugging permission.")),
            ConnectionKind.MultipleDevices => DiagnosticResult.Failed(Loc.T("Подключено несколько устройств. Оставьте одно.", "Several devices are connected. Leave only one.")),
            ConnectionKind.FastbootNoPermissions => DiagnosticResult.Failed(adapter.NoPermissionsHint),
            ConnectionKind.ToolsMissing => DiagnosticResult.Failed(Loc.T("fastboot не найден", "fastboot was not found")),
            ConnectionKind.Error => DiagnosticResult.Failed(state.Message ?? "fastboot"),
            _ => DiagnosticResult.Failed(Loc.T("Телефон не найден. ", "No phone found. ") + adapter.NoDeviceHint)
        };
    }
}

public sealed class DiskSpaceTest(AppPaths paths) : DiagnosticTest
{
    public override string Id => "space";
    public override DiagnosticGroup Group => DiagnosticGroup.Tools;
    public override string Title => Loc.T("Место на диске", "Disk space");
    public override string Description => Loc.T("Архив и распакованные образы лежат в рабочей папке", "The archive and the extracted images are kept in the working directory");

    public override Task<DiagnosticResult> RunAsync(DiagnosticContext context, IProgress<double>? progress, CancellationToken ct)
    {
        // Without a verified archive the size of the images is unknown, so only the size of the newest release is compared.
        var needed = ArchiveVerifier.SpaceReserve + (context.ArchiveReport is { IsValid: true } report ? report.ExtractedSize
            : context.ArchivePath is null && context.KnownReleases.Count > 0 ? context.KnownReleases[0].Asset.Size : 0);
        var free = DiskSpace.GetFree(paths.Work);
        var text = Loc.T($"Свободно {Format.Bytes(free)}, нужно не меньше {Format.Bytes(needed)}", $"{Format.Bytes(free)} free, at least {Format.Bytes(needed)} needed");
        return Task.FromResult(free >= needed ? DiagnosticResult.Passed(text) : DiagnosticResult.Failed(text));
    }
}

/// <summary>A quick look at the table of contents; the contents themselves are checked by <see cref="ImageCompatibilityTest"/>.</summary>
public sealed class RequiredFilesTest : DiagnosticTest
{
    public override string Id => "files";
    public override DiagnosticGroup Group => DiagnosticGroup.Image;
    public override string Title => Loc.T("Необходимые файлы", "Required files");
    public override string Description => Loc.T("Состав архива для выбранной системы", "Contents of the archive for the selected system");

    public override Task<DiagnosticResult> RunAsync(DiagnosticContext context, IProgress<double>? progress, CancellationToken ct) => Task.Run(() =>
    {
        if (context.ArchivePath is not { } path) return NoArchive();
        try
        {
            using var zip = ZipFile.OpenRead(path);
            var names = zip.Entries.Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
            var rules = context.System.Archive;
            var required = rules.Files.Where(f => f.Required).Select(f => f.Name).ToList();
            if (rules.Checksums.Required) required.Add(rules.Checksums.File);
            var missing = required.Where(n => !names.Contains(n)).ToArray();
            return missing.Length == 0
                ? DiagnosticResult.Passed(string.Join(", ", required))
                : DiagnosticResult.Failed(Loc.T($"В архиве нет: {string.Join(", ", missing)}", $"Missing from the archive: {string.Join(", ", missing)}"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return DiagnosticResult.Failed(Loc.T($"Архив не читается: {e.Message}", $"The archive cannot be read: {e.Message}"));
        }
    }, ct);

    internal static DiagnosticResult NoArchive() => DiagnosticResult.Skipped(Loc.T("Архив не выбран", "No archive selected"));
}

public sealed class ImageCompatibilityTest(Func<ArchiveVerifier> verifier, SessionLog log) : DiagnosticTest
{
    public override string Id => "image";
    public override DiagnosticGroup Group => DiagnosticGroup.Image;
    public override string Title => Loc.T("Совместимость образа", "Image compatibility");
    public override string Description => Loc.T("Контрольные суммы, формат образов и модель телефона", "Checksums, image formats and the phone model");

    public override async Task<DiagnosticResult> RunAsync(DiagnosticContext context, IProgress<double>? progress, CancellationToken ct)
    {
        if (context.ArchivePath is not { } path) return RequiredFilesTest.NoArchive();
        var report = context.ArchiveReport ?? await verifier().VerifyAsync(path, context.System, context.KnownReleases, log, null, progress, ct);
        if (report.Checks.FirstOrDefault(c => c.Status == CheckStatus.Failed) is { } failure) return DiagnosticResult.Failed($"{failure.Title}: {failure.Detail}");
        if (!report.IsValid) return DiagnosticResult.Failed(Loc.T("Проверка архива не завершена", "The verification did not finish"));
        return report.Checks.FirstOrDefault(c => c.Status == CheckStatus.Warning) is { } warning
            ? DiagnosticResult.Warning($"{warning.Title}: {warning.Detail}")
            : DiagnosticResult.Passed(Loc.T($"{Path.GetFileName(path)}: проверок пройдено {report.Checks.Count}", $"{Path.GetFileName(path)}: {report.Checks.Count} checks passed"));
    }
}

/// <summary>Collects everything needed to investigate a problem into one text file.</summary>
public sealed class ReportTest(AppPaths paths, SessionLog log, PlatformTools tools) : DiagnosticTest
{
    public const string TestId = "report";
    public override string Id => TestId;
    public override DiagnosticGroup Group => DiagnosticGroup.Report;
    public override string Title => Loc.T("Диагностический отчёт", "Diagnostic report");
    public override string Description => Loc.T("Собирает результаты проверок и журнал сеанса в один файл", "Collects the results and the session log into one file");

    /// <summary>The last report written, or null.</summary>
    public string? FilePath { get; private set; }

    public override async Task<DiagnosticResult> RunAsync(DiagnosticContext context, IProgress<double>? progress, CancellationToken ct)
    {
        try
        {
            Directory.CreateDirectory(paths.Logs);
            var path = Path.Combine(paths.Logs, $"diagnostics-{DateTime.Now:yyyyMMdd-HHmmss-fff}.txt");
            await File.WriteAllTextAsync(path, Compose(context), new UTF8Encoding(false), ct);
            FilePath = path;
            return DiagnosticResult.Passed(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return DiagnosticResult.Failed(e.Message);
        }
    }

    public string Compose(DiagnosticContext context)
    {
        var text = new StringBuilder();
        text.AppendLine("== DavinciHUB Installer: diagnostics");
        text.AppendLine($"system: {context.System.Id}, {context.System.Scenario.Method}, {context.System.Scenario.Status}");
        text.AppendLine($"release: {(context.KnownReleases.Count > 0 ? context.KnownReleases[0].Tag : "-")}");
        text.AppendLine($"archive: {context.ArchivePath ?? "-"}");
        text.AppendLine($"adb: {tools.Find("adb") ?? "-"}");
        text.AppendLine($"fastboot: {tools.Find("fastboot") ?? "-"}");
        text.AppendLine($"data: {paths.Data}");
        text.AppendLine($"work: {paths.Work}");
        text.AppendLine().AppendLine("== Tests");
        foreach (var (test, result) in context.Completed) text.AppendLine($"{result.Status,-8} {test.Title}: {result.Detail}");
        text.AppendLine().AppendLine("== Session log");
        return text.Append(log.ToText()).ToString();
    }
}
