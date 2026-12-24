using DavinciHub.Core.Infrastructure;

namespace DavinciHub.Core.Devices;

public enum ConnectionKind { Searching, ToolsMissing, NotConnected, Fastboot, FastbootNoPermissions, MultipleDevices, Android, AndroidUnauthorized, Error }

public sealed record ConnectionState(ConnectionKind Kind, string? Serial = null, string? Product = null, bool? Unlocked = null, string? Message = null);

/// <summary>Looks for a phone in Fastboot and, failing that, in Android. It only reads.</summary>
public sealed class DeviceMonitor(FastbootClient fastboot, AdbClient adb)
{
    private ConnectionState _last = new(ConnectionKind.Searching);

    /// <summary>Makes the next poll read every variable from the phone again.</summary>
    public void Forget() => _last = new ConnectionState(ConnectionKind.Searching);

    public async Task<ConnectionState> PollAsync(CancellationToken ct)
    {
        try
        {
            _last = await DetectAsync(ct);
        }
        catch (InstallerException e)
        {
            _last = new ConnectionState(ConnectionKind.Error, Message: e.Message);
        }
        return _last;
    }

    private async Task<ConnectionState> DetectAsync(CancellationToken ct)
    {
        if (fastboot.ExecutablePath is null) return new ConnectionState(ConnectionKind.ToolsMissing);

        var devices = await fastboot.ListDevicesAsync(ct);
        if (devices.Count > 1) return new ConnectionState(ConnectionKind.MultipleDevices);
        if (devices.Count == 1)
        {
            if (!devices[0].HasAccess) return new ConnectionState(ConnectionKind.FastbootNoPermissions);
            var serial = devices[0].Serial;
            // The variables cannot change while the phone stays connected, so they are read once.
            if (_last.Kind == ConnectionKind.Fastboot && _last.Serial == serial && _last.Product is not null) return _last;
            var product = await fastboot.GetVariableAsync(serial, "product", ct);
            var unlocked = await fastboot.GetVariableAsync(serial, "unlocked", ct);
            return new ConnectionState(ConnectionKind.Fastboot, serial, product, unlocked switch { "yes" => true, "no" => false, _ => null });
        }

        if (!adb.IsAvailable) return new ConnectionState(ConnectionKind.NotConnected);
        var android = await adb.ListDevicesAsync(ct);
        if (android.Count > 1) return new ConnectionState(ConnectionKind.MultipleDevices);
        if (android.Count == 0) return new ConnectionState(ConnectionKind.NotConnected);
        if (android[0].State is not (AdbState.Device or AdbState.Recovery)) return new ConnectionState(ConnectionKind.AndroidUnauthorized, android[0].Serial);
        if (_last.Kind == ConnectionKind.Android && _last.Serial == android[0].Serial && _last.Product is not null) return _last;
        return new ConnectionState(ConnectionKind.Android, android[0].Serial, await adb.GetProductAsync(android[0].Serial, ct));
    }
}
