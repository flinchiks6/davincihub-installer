using DavinciHub.Core.Archives;
using DavinciHub.Core.Devices;
using DavinciHub.Core.Install;
using DavinciHub.Core.Processes;
using Xunit.Abstractions;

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
public sealed class RealFastbootTests(ITestOutputHelper output) : IAsyncLifetime
{
    private readonly Sandbox _box = new();
    private readonly FakePhone _phone = new() { DiscardUserdata = RealFirmware is not null };
    private readonly ProcessRunner _runner = new();
    private readonly string _fastboot = Path.Combine(RealToolsFactAttribute.Directory ?? "", PlatformAdapter.Current.ExecutableName("fastboot"));

    public async Task InitializeAsync()
    {
        if (RealToolsFactAttribute.Directory is null) return;
        // fastboot waits only 0.5 s for the greeting, which the emulator may miss while it is being compiled.
        for (var attempt = 1; ; attempt++)
        {
            var result = await _runner.RunAsync(_fastboot, ["connect", _phone.Serial], new ProcessOptions { Timeout = TimeSpan.FromSeconds(20) });
            if (result.Succeeded) return;
            Assert.True(attempt < 5, result.Text);
        }
    }

    public async Task DisposeAsync()
    {
        if (RealToolsFactAttribute.Directory is not null) await _runner.RunAsync(_fastboot, ["disconnect", _phone.Serial], new ProcessOptions { Timeout = TimeSpan.FromSeconds(20) });
        _phone.Dispose();
        _box.Dispose();
    }

    /// <summary>Path to an official archive. Optional: the file is larger than 1 GB.</summary>
    private static string? RealFirmware => Environment.GetEnvironmentVariable("DAVINCIHUB_TEST_FIRMWARE") is { Length: > 0 } path ? path : null;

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
        if (RealFirmware is null) Assert.Equal(firmware.Rootfs, _phone.Partitions["userdata"].ToArray());
    }

    [RealToolsFact]
    public async Task Official_archive_is_installed_when_it_is_provided()
    {
        if (RealFirmware is null) return;
        _phone.Variables["max-download-size"] = "0x30000000";
        var profile = Sandbox.Catalog.Profiles.Single(p => p.Release.MatchesAsset(Path.GetFileName(RealFirmware)));
        var report = await _box.VerifyAsync(RealFirmware, profile);
        Assert.True(report.IsValid, string.Join('\n', report.Checks));
        // Only the origin may be uncertain here: the test does not ask GitHub.
        Assert.All(report.Checks.Where(c => c.Id != "origin"), c => Assert.Equal(CheckStatus.Passed, c.Status));
        var plan = InstallPlan.Create(profile, report);
        var result = await _box.Engine(_runner, RealToolsFactAttribute.Directory).RunAsync(plan, new InstallConfirmation(_phone.Serial, plan.Fingerprint), _box.Log, new Observer(), CancellationToken.None);

        output.WriteLine(_box.Log.ToText());
        Assert.Equal(InstallOutcome.Succeeded, result.Outcome);
        Assert.Equal(["erase:dtbo", "flash:boot", "flash:cache", "flash:userdata"], _phone.Writes.Distinct());
        foreach (var (partition, image) in new[] { ("boot", "uboot.img"), ("cache", "esp.img") })
            Assert.Equal(report.Images.Single(i => i.Name == image).Sha256, Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(_phone.Partitions[partition].ToArray())));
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
