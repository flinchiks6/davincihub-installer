using DavinciHub.Core.Archives;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Logging;
using DavinciHub.Core.Profiles;

namespace DavinciHub.Core.Devices;

public sealed class DeviceReport
{
    internal DeviceReport(string? serial, string? product, IReadOnlyList<CheckResult> checks, bool isReady)
    {
        Serial = serial;
        Product = product;
        Checks = checks;
        IsReady = isReady;
    }

    public string? Serial { get; }
    public string? Product { get; }
    public IReadOnlyList<CheckResult> Checks { get; }

    /// <summary>The device is the right model, unlocked, in the bootloader and large enough for the images.</summary>
    public bool IsReady { get; }
}

/// <summary>Read-only checks of the connected phone. Nothing here writes to the device.</summary>
public sealed class DeviceInspector(FastbootClient fastboot)
{
    /// <summary>fastboot commands the application relies on.</summary>
    public static IReadOnlyList<string> RequiredCommands { get; } = ["devices", "getvar", "flash", "erase", "reboot"];

    /// <param name="images">Verified images; their size is compared with the partitions the scenario writes.</param>
    public async Task<DeviceReport> InspectAsync(OsProfile profile, IReadOnlyList<VerifiedImage> images, SessionLog log, Action<CheckResult>? onCheck, CancellationToken ct)
    {
        var checks = new CheckList(result =>
        {
            Report(log, result);
            onCheck?.Invoke(result);
        });
        var stage = log.Stage(Loc.T("Проверка устройства", "Checking the device"));
        string? serial = null, product = null;

        DeviceReport Finish()
        {
            var ready = checks.AllAcceptable && serial is not null && product is not null;
            if (ready) stage.Succeeded(Loc.T($"Устройство готово: {product}, {serial}", $"Device ready: {product}, {serial}"));
            else stage.Failed(Loc.T("устройство не готово к установке", "the device is not ready for installation"));
            return new DeviceReport(serial, product, checks.Items.ToArray(), ready);
        }

        var current = ("tools", Loc.T("Android Platform Tools", "Android Platform Tools"));
        try
        {
            checks.Set(current.Item1, current.Item2, CheckStatus.Running);
            var version = await fastboot.GetVersionAsync(ct);
            var missing = await fastboot.FindMissingCommandsAsync(RequiredCommands, ct);
            if (version is null || missing.Count > 0)
            {
                checks.Set(current.Item1, current.Item2, CheckStatus.Failed, version is null
                    ? Loc.T("Не удалось определить версию fastboot", "The fastboot version could not be determined")
                    : Loc.T($"Этот fastboot не поддерживает: {string.Join(", ", missing)}", $"This fastboot does not support: {string.Join(", ", missing)}"));
                return Finish();
            }
            checks.Set(current.Item1, current.Item2, CheckStatus.Passed, $"fastboot {version}");
            log.Detail($"fastboot: {fastboot.ExecutablePath}");

            current = ("connection", Loc.T("Телефон в режиме Fastboot", "Phone in Fastboot mode"));
            checks.Set(current.Item1, current.Item2, CheckStatus.Running);
            var devices = await fastboot.ListDevicesAsync(ct);
            if (devices.Count != 1 || !devices[0].HasAccess)
            {
                checks.Set(current.Item1, current.Item2, CheckStatus.Failed, devices.Count switch
                {
                    0 => Loc.T("Не найден. ", "Not found. ") + fastboot.Tools.Adapter.NoDeviceHint,
                    1 => fastboot.Tools.Adapter.NoPermissionsHint,
                    _ => Loc.T($"Подключено устройств: {devices.Count}. Оставьте только тот телефон, на который ставите систему.",
                        $"{devices.Count} devices are connected. Leave only the phone you are installing to.")
                });
                return Finish();
            }
            serial = devices[0].Serial;
            checks.Set(current.Item1, current.Item2, CheckStatus.Passed, serial);

            current = ("product", Loc.T("Модель устройства", "Device model"));
            checks.Set(current.Item1, current.Item2, CheckStatus.Running);
            product = await QueryAsync(serial, "product", log, ct);
            var supported = product is not null && profile.Compatibility.Products.Contains(product, StringComparer.Ordinal);
            checks.Set(current.Item1, current.Item2, supported ? CheckStatus.Passed : CheckStatus.Failed, supported
                ? $"{profile.Compatibility.DeviceName} ({product})"
                : Loc.T($"Обнаружено «{product ?? "нет ответа"}», а прошивка предназначена для {profile.Compatibility.DeviceName} ({string.Join(", ", profile.Compatibility.Products)}). Установка запрещена.",
                    $"Found \"{product ?? "no answer"}\", but the firmware is made for {profile.Compatibility.DeviceName} ({string.Join(", ", profile.Compatibility.Products)}). Installation is not allowed."));
            if (!supported) return Finish();

            current = ("unlocked", Loc.T("Загрузчик разблокирован", "Bootloader unlocked"));
            checks.Set(current.Item1, current.Item2, CheckStatus.Running);
            var unlocked = await QueryAsync(serial, "unlocked", log, ct);
            checks.Set(current.Item1, current.Item2, unlocked == "yes" ? CheckStatus.Passed : CheckStatus.Failed, unlocked == "yes"
                ? "unlocked: yes"
                : Loc.T($"Загрузчик заблокирован (unlocked: {unlocked ?? "нет ответа"}). Разблокируйте его через Mi Unlock.", $"The bootloader is locked (unlocked: {unlocked ?? "no answer"}). Unlock it with Mi Unlock."));
            if (unlocked != "yes") return Finish();

            current = ("mode", Loc.T("Режим загрузчика", "Bootloader mode"));
            checks.Set(current.Item1, current.Item2, CheckStatus.Running);
            var userspace = await QueryAsync(serial, "is-userspace", log, ct);
            checks.Set(current.Item1, current.Item2, userspace == "yes" ? CheckStatus.Failed : CheckStatus.Passed, userspace == "yes"
                ? Loc.T("Телефон в fastbootd. Перезагрузите его в обычный Fastboot: «Громкость вниз» + «Питание».", "The phone is in fastbootd. Restart it into regular Fastboot: Volume Down + Power.")
                : Loc.T("Обычный Fastboot", "Regular Fastboot"));
            if (userspace == "yes") return Finish();

            foreach (var step in profile.Scenario.Steps.Where(s => s.Action == StepAction.Flash))
            {
                current = ("partition:" + step.Partition, Loc.T($"Раздел {step.Partition}", $"Partition {step.Partition}"));
                checks.Set(current.Item1, current.Item2, CheckStatus.Running);
                var size = FastbootOutput.ParseSize(await QueryAsync(serial, "partition-size:" + step.Partition, log, ct));
                var image = images.FirstOrDefault(i => i.Name == step.Image);
                if (size is null)
                    checks.Set(current.Item1, current.Item2, CheckStatus.Failed, Loc.T("Загрузчик не сообщил размер раздела", "The bootloader did not report the partition size"));
                else if (image is not null && image.ExpandedSize > size)
                    checks.Set(current.Item1, current.Item2, CheckStatus.Failed, Loc.T(
                        $"{image.Name} не помещается: нужно {Format.Bytes(image.ExpandedSize)}, есть {Format.Bytes(size.Value)}",
                        $"{image.Name} does not fit: {Format.Bytes(image.ExpandedSize)} needed, {Format.Bytes(size.Value)} available"));
                else
                    checks.Set(current.Item1, current.Item2, CheckStatus.Passed, image is null
                        ? Format.Bytes(size.Value)
                        : Loc.T($"{image.Name}: {Format.Bytes(image.ExpandedSize)} из {Format.Bytes(size.Value)}", $"{image.Name}: {Format.Bytes(image.ExpandedSize)} of {Format.Bytes(size.Value)}"));
            }

            // Not every bootloader reports the battery, so a missing answer is not a problem.
            if (await QueryAsync(serial, "battery-soc-ok", log, ct) == "no")
                checks.Set("battery", Loc.T("Заряд батареи", "Battery charge"), CheckStatus.Warning,
                    Loc.T("Заряд низкий. Зарядите телефон, прежде чем продолжать.", "The battery is low. Charge the phone before you continue."));
        }
        catch (InstallerException e)
        {
            checks.Set(current.Item1, current.Item2, CheckStatus.Failed, e.Message);
        }
        return Finish();
    }

    private async Task<string?> QueryAsync(string serial, string variable, SessionLog log, CancellationToken ct)
    {
        log.Detail($"$ fastboot -s {serial} getvar {variable}");
        return await fastboot.GetVariableAsync(serial, variable, ct, line => log.Detail("  " + line));
    }

    private static void Report(SessionLog log, CheckResult check)
    {
        var text = check.Detail.Length > 0 ? $"{check.Title}: {check.Detail}" : check.Title;
        switch (check.Status)
        {
            case CheckStatus.Passed: log.Success(text); break;
            case CheckStatus.Warning: log.Warning(text); break;
            case CheckStatus.Failed: log.Error(text); break;
        }
    }
}
