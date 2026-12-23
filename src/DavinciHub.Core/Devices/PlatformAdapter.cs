using DavinciHub.Core.Infrastructure;

namespace DavinciHub.Core.Devices;

/// <summary>Everything that differs between operating systems when Android Platform Tools are located and started.</summary>
public abstract class PlatformAdapter
{
    public static PlatformAdapter Current { get; } = OperatingSystem.IsWindows() ? new WindowsPlatformAdapter() : new LinuxPlatformAdapter();

    public abstract string ExecutableName(string tool);

    /// <summary>Well-known install locations besides the bundled copy and PATH.</summary>
    public abstract IEnumerable<string> SdkDirectories();

    /// <summary>Makes a found tool startable, if the operating system needs it.</summary>
    public virtual void Prepare(string executable) { }

    /// <summary>What to check when the phone is in Fastboot but is not listed.</summary>
    public abstract string NoDeviceHint { get; }

    /// <summary>Shown when the device is visible but may not be opened.</summary>
    public abstract string NoPermissionsHint { get; }
}

public sealed class LinuxPlatformAdapter : PlatformAdapter
{
    public override string ExecutableName(string tool) => tool;

    public override IEnumerable<string> SdkDirectories()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (home.Length > 0) yield return Path.Combine(home, "Android", "Sdk", "platform-tools");
        yield return "/opt/android-sdk/platform-tools";
        yield return "/usr/lib/android-sdk/platform-tools";
    }

    public override void Prepare(string executable)
    {
        // Some archive managers drop the executable bit of the bundled tools.
        const UnixFileMode execute = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
        if (OperatingSystem.IsWindows()) return;
        try
        {
            var mode = File.GetUnixFileMode(executable);
            if ((mode & UnixFileMode.UserExecute) == 0) File.SetUnixFileMode(executable, mode | execute);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Starting the tool reports the actual reason.
        }
    }

    public override string NoDeviceHint => Loc.T(
        "Проверьте кабель и попробуйте другой порт USB. На экране телефона должно быть слово FASTBOOT.",
        "Check the cable and try another USB port. The phone screen must show FASTBOOT.");

    public override string NoPermissionsHint => Loc.T(
        "Нет прав на USB-устройство. Установите правило udev из файла 51-davincihub.rules (см. README) и переподключите телефон.",
        "No permission to access the USB device. Install the udev rule from 51-davincihub.rules (see README) and reconnect the phone.");
}

public sealed class WindowsPlatformAdapter : PlatformAdapter
{
    public override string ExecutableName(string tool) => tool + ".exe";

    public override IEnumerable<string> SdkDirectories()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (local.Length > 0) yield return Path.Combine(local, "Android", "Sdk", "platform-tools");
        yield return @"C:\platform-tools";
    }

    public override string NoDeviceHint => Loc.T(
        "Проверьте кабель и порт USB. Если на экране телефона написано FASTBOOT, установите Google USB Driver (Android Bootloader Interface) через Диспетчер устройств.",
        "Check the cable and the USB port. If the phone screen shows FASTBOOT, install the Google USB Driver (Android Bootloader Interface) in Device Manager.");

    public override string NoPermissionsHint => Loc.T(
        "Windows не даёт открыть USB-устройство. Закройте другие программы, работающие с телефоном, и переподключите его.",
        "Windows does not allow opening the USB device. Close other programs that use the phone and reconnect it.");
}
