using DavinciHub.Core.Archives;
using DavinciHub.Core.Devices;
using DavinciHub.Core.Install;
using DavinciHub.Core.Processes;

namespace DavinciHub.Tests;

/// <summary>Runs only when DAVINCIHUB_TEST_TOOLS points to the official platform-tools. The build always sets it.</summary>
public sealed class RealToolsFactAttribute : FactAttribute
{
    public static string? Directory { get; } = Environment.GetEnvironmentVariable("DAVINCIHUB_TEST_TOOLS");

    public RealToolsFactAttribute()
    {
        if (string.IsNullOrEmpty(Directory)) Skip = "DAVINCIHUB_TEST_TOOLS is not set";
    }
}

/// <summary>The official fastboot, started exactly as in production, against an emulated bootloader.</summary>
public sealed class RealFastbootTests : IAsyncLifetime
{
    private readonly Sandbox _box = new();
    private readonly FakePhone _phone = new();
    private readonly ProcessRunner _runner = new();
    private readonly string _fastboot = Path.Combine(RealToolsFactAttribute.Directory ?? "", PlatformAdapter.Current.ExecutableName("fastboot"));

    public async Task InitializeAsync()
    {
        if (RealToolsFactAttribute.Directory is null) return;
        var result = await _runner.RunAsync(_fastboot, ["connect", _phone.Serial], new ProcessOptions { Timeout = TimeSpan.FromSeconds(20) });
        Assert.True(result.Succeeded, result.Text);
    }

    public async Task DisposeAsync()
    {
        if (RealToolsFactAttribute.Directory is not null) await _runner.RunAsync(_fastboot, ["disconnect", _phone.Serial], new ProcessOptions { Timeout = TimeSpan.FromSeconds(20) });
        _phone.Dispose();
        _box.Dispose();
    }

    private async Task<(InstallResult Result, Firmware Firmware)> InstallAsync()
    {
        Firmware firmware = null!;
        var report = await _box.VerifyAsync(_box.Zip(f => firmware = f));
        var plan = InstallPlan.Create(Sandbox.Ubuntu, report);
        var result = await _box.Engine(_runner, RealToolsFactAttribute.Directory).RunAsync(plan, new InstallConfirmation(_phone.Serial, plan.Fingerprint), _box.Log, new Observer(), CancellationToken.None);
        return (result, firmware);
    }

    [RealToolsFact]
    public async Task Phone_is_detected_and_inspected()
    {
        var fastboot = _box.Fastboot(_runner, RealToolsFactAttribute.Directory);
        var state = await new DeviceMonitor(fastboot, new AdbClient(_runner, fastboot.Tools)).PollAsync(CancellationToken.None);
        Assert.Equal(new ConnectionState(ConnectionKind.Fastboot, _phone.Serial, "davinci", true), state);

        var images = (await _box.VerifyAsync(_box.Zip())).Images;
        var report = await new DeviceInspector(fastboot).InspectAsync(Sandbox.Ubuntu, images, _box.Log, null, CancellationToken.None);
        Assert.True(report.IsReady, string.Join('\n', report.Checks));

        _phone.Variables["unlocked"] = "no";
        report = await new DeviceInspector(fastboot).InspectAsync(Sandbox.Ubuntu, images, _box.Log, null, CancellationToken.None);
        Assert.False(report.IsReady);
        Assert.Equal("unlocked", report.Checks.Single(c => c.Status == CheckStatus.Failed).Id);
        Assert.Empty(_phone.Writes);
    }

    [RealToolsFact]
    public async Task Written_partitions_match_the_images_byte_for_byte()
    {
        var (result, firmware) = await InstallAsync();

        Assert.True(result.Outcome == InstallOutcome.Succeeded, _box.Log.ToText());
        Assert.Equal(["erase:dtbo", "flash:boot", "flash:cache", "flash:userdata"], _phone.Writes.Distinct());
        // The images are larger than max-download-size, so fastboot had to split them.
        Assert.True(_phone.Writes.Count(w => w == "flash:userdata") > 1);
        Assert.Equal(firmware.Files["uboot.img"], _phone.Partitions["boot"].ToArray());
        Assert.Equal(firmware.Files["esp.img"], _phone.Partitions["cache"].ToArray());
        Assert.Equal(firmware.Rootfs, _phone.Partitions["userdata"].ToArray());
    }

    [RealToolsFact]
    public async Task Bootloader_error_is_reported_and_stops_the_installation()
    {
        _phone.FailOn = "flash:cache";
        var (result, _) = await InstallAsync();

        Assert.Equal(InstallOutcome.Failed, result.Outcome);
        Assert.Contains("write failure", result.Message);
        Assert.Equal(["erase:dtbo", "flash:boot", "flash:cache"], _phone.Writes);
    }

    [RealToolsFact]
    public async Task Unknown_serial_does_not_hang()
    {
        var fastboot = _box.Fastboot(_runner, RealToolsFactAttribute.Directory);
        var error = await Assert.ThrowsAsync<Core.Infrastructure.InstallerException>(() => fastboot.GetVariableAsync("no-such-device", "product", CancellationToken.None));
        Assert.Contains("no-such-device", error.Message);
    }
}
