using System.Diagnostics;
using DavinciHub.Core.Archives;
using DavinciHub.Core.Devices;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Logging;
using DavinciHub.Core.Profiles;

namespace DavinciHub.Core.Install;

public enum StageStatus { Pending, Running, Succeeded, Failed, Skipped }

public sealed record StageUpdate(string Id, string Title, StageStatus Status, TimeSpan? Duration = null);

public enum InstallOutcome { Succeeded, Failed, Cancelled }

/// <param name="DeviceModified">True once a write command was started; the phone may no longer boot its previous system.</param>
public sealed record InstallResult(InstallOutcome Outcome, bool DeviceModified, string Message, IReadOnlyList<StageUpdate> Stages, TimeSpan Duration);

public interface IInstallObserver
{
    void OnStage(StageUpdate update);
    void OnProgress(double fraction, string? activity);

    /// <summary>From this moment on the installation cannot be cancelled.</summary>
    void OnPointOfNoReturn();
}

/// <summary>
/// One way to put a system on the phone. Families of systems may differ completely, so nothing outside an implementation
/// may assume how it works; <see cref="InstallScenario.Method"/> selects it.
/// </summary>
public interface IInstaller
{
    InstallMethod Method { get; }
    InstallPlan CreatePlan(OsProfile profile, VerificationReport archive);
    IReadOnlyList<StageUpdate> DescribeStages(InstallPlan plan);
    Task<InstallResult> RunAsync(InstallPlan plan, InstallConfirmation confirmation, SessionLog log, IInstallObserver observer, CancellationToken ct);
}

/// <summary>
/// Installs with <see cref="InstallMethod.FastbootImages"/>. Runs a confirmed plan: checks the phone, extracts the images, checks the phone again and then writes the partitions
/// in the order of the scenario. The first error stops everything. It never reboots the phone.
/// </summary>
public sealed class InstallEngine(FastbootClient fastboot, DeviceInspector inspector, AppPaths paths) : IInstaller
{
    private const double PreparationShare = 0.2;

    public static string CheckStageId => "check";
    public static string ExtractStageId => "extract";
    public static string StepStageId(PlannedStep step) => $"step:{step.Number}";

    InstallMethod IInstaller.Method => InstallMethod.FastbootImages;
    InstallPlan IInstaller.CreatePlan(OsProfile profile, VerificationReport archive) => InstallPlan.Create(profile, archive);
    IReadOnlyList<StageUpdate> IInstaller.DescribeStages(InstallPlan plan) => DescribeStages(plan);

    public static IReadOnlyList<StageUpdate> DescribeStages(InstallPlan plan) =>
    [
        new(CheckStageId, Loc.T("Повторная проверка устройства", "Checking the device again"), StageStatus.Pending),
        new(ExtractStageId, Loc.T("Распаковка образов", "Extracting the images"), StageStatus.Pending),
        .. plan.Steps.Select(s => new StageUpdate(StepStageId(s), s.Command, StageStatus.Pending))
    ];

    public async Task<InstallResult> RunAsync(InstallPlan plan, InstallConfirmation confirmation, SessionLog log, IInstallObserver observer, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var stages = DescribeStages(plan).ToList();
        var modified = false;
        var directory = Path.Combine(paths.Work, "session-" + Guid.NewGuid().ToString("N"));

        void Update(string id, StageStatus status, TimeSpan? duration = null)
        {
            var index = stages.FindIndex(s => s.Id == id);
            stages[index] = stages[index] with { Status = status, Duration = duration };
            observer.OnStage(stages[index]);
        }

        InstallResult Complete(InstallOutcome outcome, string message)
        {
            foreach (var stage in stages.ToArray())
            {
                if (stage.Status == StageStatus.Running) Update(stage.Id, outcome == InstallOutcome.Cancelled ? StageStatus.Skipped : StageStatus.Failed);
                else if (stage.Status == StageStatus.Pending) Update(stage.Id, StageStatus.Skipped);
            }
            var text = $"{message} · {Format.Duration(watch.Elapsed)}";
            if (outcome == InstallOutcome.Succeeded) log.Success(text);
            else if (outcome == InstallOutcome.Cancelled) log.Warning(text);
            else log.Error(text);
            return new InstallResult(outcome, modified, message, stages.ToArray(), watch.Elapsed);
        }

        async Task RunStageAsync(string id, Func<Task> action)
        {
            var timer = Stopwatch.StartNew();
            var title = stages.First(s => s.Id == id).Title;
            log.Info(title + "…");
            Update(id, StageStatus.Running);
            await action();
            Update(id, StageStatus.Succeeded, timer.Elapsed);
            log.Success($"{title} · {Format.Duration(timer.Elapsed)}");
        }

        FileStream? guard = null;
        try
        {
            log.Info(Loc.T($"Установка {plan.Profile.Name} на устройство {confirmation.Serial}", $"Installing {plan.Profile.Name} on device {confirmation.Serial}"));
            if (!plan.Profile.Scenario.IsVerified || !plan.Archive.IsValid || confirmation.PlanFingerprint != plan.Fingerprint)
                throw new InstallerException(Loc.T("План установки не подтверждён.", "The installation plan is not confirmed."));

            guard = AcquireLock();
            RemoveLeftovers();
            RequireUnchangedArchive(plan.Archive);

            await RunStageAsync(CheckStageId, () => RequireReadyDeviceAsync(plan, confirmation.Serial, log, ct));

            IReadOnlyDictionary<string, string> files = new Dictionary<string, string>();
            await RunStageAsync(ExtractStageId, async () =>
            {
                var names = plan.Steps.Where(s => s.Image is not null).Select(s => s.Image!.Name).ToArray();
                var progress = new SynchronousProgress(f => observer.OnProgress(f * PreparationShare, null));
                files = await ImageExtractor.ExtractAsync(plan.Archive, names, directory, progress, ct);
                log.Success(Loc.T("SHA-256 распакованных образов совпадает", "SHA-256 of the extracted images matches"));
                // The cable may have been moved to another phone while the images were being extracted.
                await RequireReadyDeviceAsync(plan, confirmation.Serial, log, ct);
            });

            ct.ThrowIfCancellationRequested();
            observer.OnPointOfNoReturn();
            log.Warning(Loc.T("Начинается запись. Не отключайте кабель и не выключайте телефон.", "Writing starts now. Do not unplug the cable or power off the phone."));

            var total = Math.Max(1.0, plan.Steps.Sum(s => (double)(s.Image?.Length ?? 0)));
            double written = 0;
            foreach (var step in plan.Steps)
            {
                var weight = (step.Image?.Length ?? 0) / total;
                var before = written;
                await RunStageAsync(StepStageId(step), async () =>
                {
                    await RequireProductAsync(plan, confirmation.Serial);
                    log.Info($"$ fastboot -s {confirmation.Serial} {(step.Action == StepAction.Erase ? $"erase {step.Partition}" : $"flash {step.Partition} {files[step.Image!.Name]}")}");
                    modified = true;
                    var result = await WriteStepAsync(step, confirmation.Serial, files, log,
                        (fraction, activity) => observer.OnProgress(PreparationShare + (1 - PreparationShare) * (before + weight * fraction), activity));
                    if (!result.Succeeded)
                        throw new InstallerException($"{step.Command}: {result.Error}");
                });
                written += weight;
                observer.OnProgress(PreparationShare + (1 - PreparationShare) * written, null);
            }

            observer.OnProgress(1, null);
            return Complete(InstallOutcome.Succeeded, Loc.T($"{plan.Profile.Name}: все разделы записаны, ошибок нет", $"{plan.Profile.Name}: every partition was written without errors"));
        }
        catch (OperationCanceledException) when (!modified)
        {
            return Complete(InstallOutcome.Cancelled, Loc.T("Установка отменена, телефон не изменён", "Installation cancelled, the phone was not modified"));
        }
        catch (Exception e) when (e is InstallerException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            log.Error(e.Message);
            return Complete(InstallOutcome.Failed, e.Message);
        }
        finally
        {
            DeleteQuietly(directory, log);
            guard?.Dispose();
        }
    }

    private Task<FastbootCommandResult> WriteStepAsync(PlannedStep step, string serial, IReadOnlyDictionary<string, string> files, SessionLog log, Action<double, string?> progress)
    {
        int part = 0, parts = 0;
        var gate = new Lock();

        void Track(string line)
        {
            lock (gate)
            {
                if (FastbootOutput.ParseProgress(line, ref part, ref parts) is { } fraction) progress(fraction, line);
            }
        }

        void OnLine(string line)
        {
            Track(line);
            if (FastbootOutput.IsHarmlessFailure(line)) log.Warning(line + Loc.T("  [ожидаемо: у Mi 9T нет раздела super]", "  [expected: Mi 9T has no super partition]"));
            else if (FastbootOutput.IsFailure(line) || FastbootOutput.IsWaiting(line)) log.Error(line);
            else if (FastbootOutput.IsConfirmation(line)) log.Success(line);
            else log.Info(line);
        }

        return step.Action == StepAction.Erase
            ? fastboot.EraseAsync(serial, step.Partition, OnLine, Track)
            : fastboot.FlashAsync(serial, step.Partition, files[step.Image!.Name], OnLine, Track);
    }

    private async Task RequireReadyDeviceAsync(InstallPlan plan, string serial, SessionLog log, CancellationToken ct)
    {
        var report = await inspector.InspectAsync(plan.Profile, plan.Archive.Images, log, null, ct);
        if (!report.IsReady)
            throw new InstallerException(report.Checks.LastOrDefault(c => c.Status == CheckStatus.Failed)?.Detail ?? Loc.T("Устройство не готово.", "The device is not ready."));
        if (report.Serial != serial)
            throw new InstallerException(Loc.T($"Подключено другое устройство ({report.Serial}). Установка подтверждена для {serial}.", $"Another device is connected ({report.Serial}). The installation was confirmed for {serial}."));
    }

    /// <summary>Asked before every write command, on the same serial number.</summary>
    private async Task RequireProductAsync(InstallPlan plan, string serial)
    {
        var product = await fastboot.GetVariableAsync(serial, "product", CancellationToken.None);
        if (product is null || !plan.Profile.Compatibility.Products.Contains(product, StringComparer.Ordinal))
            throw new InstallerException(Loc.T($"Устройство ответило «{product ?? "ничего"}» вместо ожидаемой модели.", $"The device answered \"{product ?? "nothing"}\" instead of the expected model."));
    }

    private static void RequireUnchangedArchive(VerificationReport archive)
    {
        var file = new FileInfo(archive.ZipPath);
        if (!file.Exists || file.Length != archive.ZipLength || file.LastWriteTimeUtc != archive.ZipModifiedUtc)
            throw new InstallerException(Loc.T("Архив изменился после проверки. Проверьте его заново.", "The archive changed after verification. Verify it again."));
    }

    /// <summary>Two copies of the application must never write to a phone at the same time.</summary>
    private FileStream AcquireLock()
    {
        Directory.CreateDirectory(paths.Data);
        try
        {
            return new FileStream(paths.InstallLock, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException e)
        {
            throw new InstallerException(Loc.T("Установка уже выполняется в другом окне программы.", "An installation is already running in another window."), e);
        }
    }

    /// <summary>Images left behind by a crashed session. The lock guarantees that nobody is using them.</summary>
    private void RemoveLeftovers()
    {
        if (!Directory.Exists(paths.Work)) return;
        foreach (var directory in Directory.GetDirectories(paths.Work, "session-*")) DeleteQuietly(directory, null);
    }

    private static void DeleteQuietly(string directory, SessionLog? log)
    {
        try
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log?.Warning(Loc.T($"Временные файлы не удалены: {directory}", $"Temporary files were not deleted: {directory}"));
        }
    }

    /// <summary>Unlike <see cref="Progress{T}"/>, reports in order and on the calling thread.</summary>
    private sealed class SynchronousProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
