namespace DavinciHub.Core.Profiles;

/// <summary>
/// The last line of defence against a wrong configuration: partitions a scenario may touch at all.
/// Everything here is restored by a stock fastboot ROM. Bootloader, radio, calibration and identity partitions
/// (xbl, abl, tz, modem, persist, modemst*, fsg, …) are absent on purpose and cannot be enabled from JSON.
/// </summary>
public static class PartitionPolicy
{
    private static readonly HashSet<string> Flashable = new(StringComparer.Ordinal)
    {
        "boot", "dtbo", "cache", "userdata", "recovery", "system", "vendor", "vbmeta"
    };

    private static readonly HashSet<string> Erasable = new(StringComparer.Ordinal) { "dtbo", "cache", "userdata" };

    public static bool IsAllowed(StepAction action, string partition) =>
        (action == StepAction.Erase ? Erasable : Flashable).Contains(partition);
}
