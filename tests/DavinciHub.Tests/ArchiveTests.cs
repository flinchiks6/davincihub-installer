using System.IO.Compression;
using System.Text;
using DavinciHub.Core.Archives;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Releases;

namespace DavinciHub.Tests;

public sealed class ArchiveTests : IDisposable
{
    private readonly Sandbox _box = new();

    public void Dispose() => _box.Dispose();

    private static CheckStatus Status(VerificationReport report, string id) => report.Checks.Single(c => c.Id == id).Status;

    [Fact]
    public async Task Official_structure_is_accepted_and_nothing_is_extracted()
    {
        var report = await _box.VerifyAsync(_box.Zip());

        Assert.True(report.IsValid, string.Join('\n', report.Checks));
        Assert.Equal(["esp.img", "rootfs.img", "uboot.img"], report.Images.Select(i => i.Name).Order());
        Assert.Equal(800 * Firmware.BlockSize, report.Images.Single(i => i.Name == "rootfs.img").ExpandedSize);
        Assert.False(Directory.Exists(_box.Paths.Work));
    }

    [Theory]
    [InlineData("uboot.img")]
    [InlineData("esp.img")]
    [InlineData("rootfs.img")]
    public async Task Missing_image_blocks(string name)
    {
        var report = await _box.VerifyAsync(_box.Zip(f => f.Files.Remove(name)));
        Assert.False(report.IsValid);
        Assert.Equal(CheckStatus.Failed, Status(report, "file:" + name));
    }

    [Fact]
    public async Task Wrong_checksum_blocks()
    {
        var report = await _box.VerifyAsync(_box.Zip(f => f.WrongSums["rootfs.img"] = new string('0', 64)));
        Assert.False(report.IsValid);
        Assert.Equal(CheckStatus.Failed, Status(report, "sha:rootfs.img"));
        Assert.Equal(CheckStatus.Passed, Status(report, "sha:uboot.img"));
    }

    [Fact]
    public async Task Checksum_file_is_required_only_when_the_profile_says_so()
    {
        var zip = _box.Zip(f => f.WithSums = false);
        Assert.False((await _box.VerifyAsync(zip, Sandbox.Ubuntu)).IsValid);

        var archive = Sandbox.Ubuntu.Archive;
        var lenient = Sandbox.Ubuntu with { Archive = archive with { Checksums = archive.Checksums with { Required = false } } };
        var report = await _box.VerifyAsync(zip, lenient);
        Assert.True(report.IsValid, string.Join('\n', report.Checks));
        Assert.Equal(CheckStatus.Warning, Status(report, "sums"));
    }

    [Fact]
    public async Task Image_for_another_phone_blocks()
    {
        var report = await _box.VerifyAsync(_box.Zip(f => f.Files["uboot.img"] = Firmware.Image(200_000, "ANDROID!", "xiaomi,raphael")));
        Assert.False(report.IsValid);
        Assert.Equal(CheckStatus.Failed, Status(report, "compatibility"));
    }

    [Theory]
    [InlineData("../evil.sh")]
    [InlineData("a/../../evil.sh")]
    [InlineData("/etc/cron.d/evil")]
    [InlineData("..\\evil.exe")]
    [InlineData("C:/evil.exe")]
    public async Task Path_traversal_blocks(string name)
    {
        var report = await _box.VerifyAsync(_box.Zip(f => f.Extra = zip => Firmware.Add(zip, name, "x"u8.ToArray())));
        Assert.False(report.IsValid);
        Assert.Equal(CheckStatus.Failed, Status(report, "paths"));
    }

    [Fact]
    public async Task Symbolic_link_blocks()
    {
        var report = await _box.VerifyAsync(_box.Zip(f => f.Extra = zip =>
        {
            var link = zip.CreateEntry("link");
            link.ExternalAttributes = unchecked((int)0xA1FF0000);
            using var stream = link.Open();
            stream.Write("/etc/passwd"u8);
        }));
        Assert.False(report.IsValid);
        Assert.Equal(CheckStatus.Failed, Status(report, "paths"));
    }

    [Fact]
    public async Task File_that_is_not_a_zip_blocks()
    {
        var path = Path.Combine(_box.Root, "text.zip");
        File.WriteAllText(path, "this is not an archive");
        var report = await _box.VerifyAsync(path);
        Assert.False(report.IsValid);
        Assert.Equal(CheckStatus.Failed, Status(report, "zip"));
    }

    [Fact]
    public async Task Interrupted_copy_blocks()
    {
        var path = _box.Zip();
        using (var file = new FileStream(path, FileMode.Open)) file.SetLength(file.Length / 2);
        Assert.False((await _box.VerifyAsync(path)).IsValid);
    }

    [Fact]
    public async Task Damaged_contents_block()
    {
        var path = _box.Zip();
        using (var file = new FileStream(path, FileMode.Open))
        {
            // The first entry is uboot.img: 30 bytes of header, 9 bytes of name, then random (stored or deflated) data.
            file.Position = 100_000;
            file.Write(new byte[64]);
        }
        var report = await _box.VerifyAsync(path);
        Assert.False(report.IsValid);
        Assert.Contains(report.Checks, c => c.Status == CheckStatus.Failed && c.Id is "integrity" or "sha:uboot.img");
    }

    [Fact]
    public async Task Origin_is_compared_with_the_published_digest()
    {
        var path = _box.Zip();
        var digest = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));

        async Task<CheckStatus> OriginAsync(string sha)
        {
            var url = new Uri("https://github.com/a/b");
            var release = new ReleaseInfo("t", "1", "n", DateTimeOffset.Now, "", url, new ReleaseAsset(1, "a.zip", new FileInfo(path).Length, sha, url, url));
            var report = await new ArchiveVerifier(_box.Paths.Work).VerifyAsync(path, Sandbox.Ubuntu, [release], _box.Log, null, null, CancellationToken.None);
            Assert.True(report.IsValid);
            return Status(report, "origin");
        }

        Assert.Equal(CheckStatus.Passed, await OriginAsync(digest));
        Assert.Equal(CheckStatus.Warning, await OriginAsync(new string('1', 64)));
    }

    [Fact]
    public async Task Archive_replaced_after_verification_is_not_extracted()
    {
        var path = _box.Zip();
        var report = await _box.VerifyAsync(path);
        File.Delete(path);
        new Firmware().Write(path);

        var target = Path.Combine(_box.Paths.Work, "x");
        await Assert.ThrowsAsync<InstallerException>(() => ImageExtractor.ExtractAsync(report, ["uboot.img"], target, null, CancellationToken.None));
    }

    [Fact]
    public void Checksum_list_is_parsed_strictly()
    {
        var hash = new string('a', 64);
        Assert.Equal(hash, Sha256Sums.Parse($"{hash} *./uboot.img\r\n")["uboot.img"]);
        Assert.Throws<InstallerException>(() => Sha256Sums.Parse("hello"));
        Assert.Throws<InstallerException>(() => Sha256Sums.Parse($"{hash}  ../uboot.img"));
        Assert.Throws<InstallerException>(() => Sha256Sums.Parse(""));
    }
}
