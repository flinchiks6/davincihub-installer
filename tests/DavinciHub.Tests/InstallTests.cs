using DavinciHub.Core.Archives;
using DavinciHub.Core.Devices;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Install;
using DavinciHub.Core.Logging;

namespace DavinciHub.Tests;

public sealed class InstallTests : IDisposable
{
    private readonly Sandbox _box = new();
    private readonly FakeFastboot _phone = new();

    public void Dispose() => _box.Dispose();

    private async Task<InstallResult> InstallAsync(Observer? observer = null, string? serial = null, Action<string>? beforeRun = null, CancellationToken ct = default)
    {
        var zip = _box.Zip();
        var report = await _box.VerifyAsync(zip);
        Assert.True(report.IsValid);
        var plan = InstallPlan.Create(Sandbox.Ubuntu, report);
        beforeRun?.Invoke(zip);
        return await _box.Engine(_phone).RunAsync(plan, new InstallConfirmation(serial ?? _phone.Serial!, plan.Fingerprint), _box.Log, observer ?? new Observer(), ct);
    }

    private void AssertNothingWritten(InstallResult result)
    {
        Assert.NotEqual(InstallOutcome.Succeeded, result.Outcome);
        Assert.False(result.DeviceModified);
        Assert.Empty(_phone.Writes);
    }

    [Fact]
    public async Task Partitions_are_written_in_the_official_order()
    {
        var observer = new Observer();
        var result = await InstallAsync(observer);

        Assert.Equal(InstallOutcome.Succeeded, result.Outcome);
        Assert.Equal(["erase dtbo", "flash boot uboot.img", "flash cache esp.img", "flash userdata rootfs.img"], _phone.Writes);
        Assert.All(result.Stages, s => Assert.True(s.Status == StageStatus.Succeeded && s.Duration is not null));
        Assert.Equal(1, observer.Fractions[^1]);
        Assert.Equal(observer.Fractions.Order(), observer.Fractions);
        Assert.Empty(Directory.GetDirectories(_box.Paths.Work));
    }

    [Theory]
    [InlineData(1, "Writing 'cache'    FAILED (remote: 'write failure')")]
    [InlineData(0, "Writing 'cache'    FAILED (remote: 'write failure')")]
    [InlineData(0, "Finished. Total time: 0.001s")]
    public async Task First_error_stops_everything(int exitCode, string line)
    {
        _phone.Answers["flash cache"] = (exitCode, [line]);
        var result = await InstallAsync();

        Assert.Equal(InstallOutcome.Failed, result.Outcome);
        Assert.True(result.DeviceModified);
        Assert.Equal(["erase dtbo", "flash boot uboot.img", "flash cache esp.img"], _phone.Writes);
        Assert.Equal(StageStatus.Failed, result.Stages.Single(s => s.Title.Contains("cache")).Status);
        Assert.Equal(StageStatus.Skipped, result.Stages.Single(s => s.Title.Contains("userdata")).Status);
        Assert.Contains(_box.Log.Snapshot(), e => e.Level == LogLevel.Error);
        Assert.DoesNotContain(_box.Log.Snapshot(), e => e.Level == LogLevel.Success && e.Message.Contains("every partition"));
    }

    [Fact]
    public async Task Another_model_is_refused()
    {
        _phone.Product = "raphael";
        AssertNothingWritten(await InstallAsync());
    }

    [Theory]
    [InlineData("no")]
    [InlineData("")]
    public async Task Locked_bootloader_is_refused(string value)
    {
        _phone.Unlocked = value;
        AssertNothingWritten(await InstallAsync());
    }

    [Fact]
    public async Task Too_small_partition_is_refused()
    {
        _phone.CacheSize = "0x1000";
        AssertNothingWritten(await InstallAsync());
    }

    [Fact]
    public async Task Missing_phone_is_refused()
    {
        _phone.Serial = null;
        AssertNothingWritten(await InstallAsync(serial: "7a1b2c3d"));
    }

    [Fact]
    public async Task Confirmation_is_valid_for_one_phone_only() => AssertNothingWritten(await InstallAsync(serial: "another"));

    [Fact]
    public async Task Archive_changed_after_verification_is_refused() =>
        AssertNothingWritten(await InstallAsync(beforeRun: zip => File.SetLastWriteTimeUtc(zip, DateTime.UtcNow.AddHours(1))));

    [Fact]
    public async Task Cancelling_before_the_first_write_leaves_the_phone_untouched()
    {
        using var cancellation = new CancellationTokenSource();
        var observer = new Observer { Stage = s => { if (s.Id == InstallEngine.ExtractStageId) cancellation.Cancel(); } };
        var result = await InstallAsync(observer, ct: cancellation.Token);
        Assert.Equal(InstallOutcome.Cancelled, result.Outcome);
        Assert.False(observer.Committed);
        AssertNothingWritten(result);
    }

    [Fact]
    public async Task Cancelling_after_the_first_write_does_not_interrupt_fastboot()
    {
        using var cancellation = new CancellationTokenSource();
        _phone.AfterWrite = _ => cancellation.Cancel();
        var result = await InstallAsync(ct: cancellation.Token);
        Assert.Equal(InstallOutcome.Succeeded, result.Outcome);
        Assert.Equal(4, _phone.Writes.Count);
    }

    [Fact]
    public async Task Phone_swapped_between_writes_stops_the_installation()
    {
        _phone.AfterWrite = command => { if (command == "flash boot") _phone.Product = "raphael"; };
        var result = await InstallAsync();
        Assert.Equal(InstallOutcome.Failed, result.Outcome);
        Assert.Equal(["erase dtbo", "flash boot uboot.img"], _phone.Writes);
    }

    [Fact]
    public async Task Disconnected_phone_stops_the_installation()
    {
        _phone.AfterWrite = _ => _phone.Serial = null;
        var result = await InstallAsync();
        Assert.Equal(InstallOutcome.Failed, result.Outcome);
        Assert.Equal(["erase dtbo"], _phone.Writes);
    }

    [Fact]
    public async Task Locked_scenario_and_invalid_archive_have_no_plan()
    {
        var arch = await _box.VerifyAsync(_box.Zip(name: "Arch-Davinci-9.9.9.zip"), Sandbox.Arch);
        Assert.True(arch.IsValid);
        Assert.Throws<InstallerException>(() => InstallPlan.Create(Sandbox.Locked, arch));
        Assert.Throws<InstallerException>(() => InstallPlan.Create(Sandbox.Ubuntu, arch));

        var broken = await _box.VerifyAsync(_box.Zip(f => f.Files.Remove("esp.img"), "broken.zip"));
        Assert.Throws<InstallerException>(() => InstallPlan.Create(Sandbox.Ubuntu, broken));
    }

    [Fact]
    public void Fastboot_output_is_interpreted()
    {
        Assert.Equal(["abc", "tcp:127.0.0.1:5554"], FastbootOutput.ParseDevices(["abc\tfastboot", "tcp:127.0.0.1:5554\t fastboot", "", "< waiting for any device >"]).Select(d => d.Serial));
        Assert.False(Assert.Single(FastbootOutput.ParseDevices(["no permissions; see [http://developer.android.com/tools/device.html]\tfastboot"])).HasAccess);
        Assert.Equal("davinci", FastbootOutput.ParseVariable(["(bootloader) product: davinci", "Finished. Total time: 0.001s"], "product"));
        Assert.Null(FastbootOutput.ParseVariable(["getvar:product FAILED (remote: 'x')"], "product"));
        Assert.Equal(0x1A00000000, FastbootOutput.ParseSize("0x1A00000000"));
        Assert.Equal(0x8000000, FastbootOutput.ParseSize(" 8000000".Trim()));

        int part = 0, parts = 0;
        Assert.Equal(0, FastbootOutput.ParseProgress("Sending sparse 'userdata' 1/4 (786428 KB)", ref part, ref parts));
        Assert.Equal(0.125, FastbootOutput.ParseProgress("Sending sparse 'userdata' 1/4 (786428 KB)   OKAY [ 0.209s]", ref part, ref parts));
        Assert.Equal(0.25, FastbootOutput.ParseProgress("Writing 'userdata'    OKAY [ 0.001s]", ref part, ref parts));
    }
}
