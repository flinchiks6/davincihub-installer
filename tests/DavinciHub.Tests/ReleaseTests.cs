using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Releases;

namespace DavinciHub.Tests;

public sealed class ReleaseTests : IDisposable
{
    private readonly Sandbox _box = new();

    public void Dispose() => _box.Dispose();

    [Fact]
    public async Task Firmware_is_chosen_and_the_kernel_release_is_ignored()
    {
        var http = FakeHttp.GitHub();
        var lookup = await new GitHubReleaseService(new HttpClient(http)).FindAsync(Sandbox.Ubuntu, CancellationToken.None);

        var release = Assert.Single(lookup.Known);
        Assert.Equal(("ubuntu-gnome-0.1.0", "0.1.0"), (release.Tag, release.Version));
        Assert.Equal(1434273835, release.Asset.Size);
        Assert.Equal("d62c0100111513e91d122c154e69b7a21fab04176e2b571cbdfa81cdf2ac3c69", release.Asset.Sha256);
        // Only metadata may be requested, never the archive.
        Assert.All(http.Requests, r => Assert.Equal("api.github.com", r.RequestUri!.Host));
        Assert.Single(http.Requests);
    }

    /// <summary>The build workflow of Arch-Davinci marks its firmware as a prerelease, so that mark must not hide it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Arch_firmware_is_chosen_and_the_build_inputs_are_ignored(bool prerelease)
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "arch-releases.json"));
        if (prerelease) json = json.Replace("\"prerelease\": false", "\"prerelease\": true");
        var http = new FakeHttp(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        var release = Assert.Single((await new GitHubReleaseService(new HttpClient(http)).FindAsync(Sandbox.Arch, CancellationToken.None)).Known);

        Assert.Equal(("arch-davinci-0.1.0", "0.1.0"), (release.Tag, release.Version));
        Assert.Equal(("Arch-Davinci-0.1.0.zip", 1895693199L), (release.Asset.Name, release.Asset.Size));
        Assert.Equal("49e88a86f6dc35bd6bde2a85de509a0791e43312bed4d7e53791bd722644b57d", release.Asset.Sha256);
    }

    [Fact]
    public async Task Unavailable_repository_is_explained()
    {
        var http = new FakeHttp(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var lookup = await new GitHubReleaseService(new HttpClient(http)).FindAsync(Sandbox.Arch, CancellationToken.None);
        Assert.Equal(ReleaseLookupStatus.RepositoryUnavailable, lookup.Status);
        Assert.Contains("flinchiks6/Arch-Davinci", lookup.Message);
    }

    [Fact]
    public async Task Saved_answer_is_used_when_github_is_unreachable()
    {
        await new GitHubReleaseService(new HttpClient(FakeHttp.GitHub()), _box.Paths.Cache).FindAsync(Sandbox.Ubuntu, CancellationToken.None);
        var offline = new GitHubReleaseService(new HttpClient(new FakeHttp(_ => throw new HttpRequestException("offline"))), _box.Paths.Cache);
        var lookup = await offline.FindAsync(Sandbox.Ubuntu, CancellationToken.None);
        Assert.True(lookup.FromCache);
        Assert.NotNull(lookup.Latest);
    }

    [Fact]
    public async Task Rate_limit_is_reported()
    {
        var http = new FakeHttp(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Forbidden);
            response.Headers.Add("x-ratelimit-remaining", "0");
            return response;
        });
        Assert.Equal(ReleaseLookupStatus.RateLimited, (await new GitHubReleaseService(new HttpClient(http)).FindAsync(Sandbox.Ubuntu, CancellationToken.None)).Status);
    }

    private static readonly Uri Url = new("https://github.com/a/b/f.zip");
    private readonly byte[] _content = RandomNumberGenerator.GetBytes(300_000);

    private ReleaseAsset Asset(string? sha = null) => new(7, "f.zip", _content.Length, sha ?? Convert.ToHexStringLower(SHA256.HashData(_content)), Url, Url);

    private HttpResponseMessage Serve(HttpRequestMessage request, int? limit = null)
    {
        var from = (int)(request.Headers.Range?.Ranges.Single().From ?? 0);
        var body = _content[from..(limit ?? _content.Length)];
        var response = new HttpResponseMessage(from > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK) { Content = new ByteArrayContent(body) };
        if (from > 0) response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, _content.Length - 1, _content.Length);
        return response;
    }

    [Fact]
    public async Task Interrupted_download_resumes()
    {
        var attempts = 0;
        var http = new FakeHttp(r => Serve(r, ++attempts == 1 ? 100_000 : null));
        var service = new DownloadService(new HttpClient(http)) { RetryDelay = TimeSpan.Zero };
        var path = await service.DownloadAsync(Asset(), _box.Paths.Downloads, null, _box.Log, CancellationToken.None);

        Assert.Equal(_content, File.ReadAllBytes(path));
        Assert.Equal(100_000, http.Requests[1].Headers.Range!.Ranges.Single().From);
        Assert.Equal([path], Directory.GetFiles(_box.Paths.Downloads));
    }

    [Fact]
    public async Task Damaged_download_is_deleted_and_never_returned()
    {
        var service = new DownloadService(new HttpClient(new FakeHttp(r => Serve(r))));
        await Assert.ThrowsAsync<InstallerException>(() => service.DownloadAsync(Asset(new string('0', 64)), _box.Paths.Downloads, null, _box.Log, CancellationToken.None));
        Assert.Empty(Directory.GetFiles(_box.Paths.Downloads));
    }

    [Fact]
    public async Task Existing_user_file_is_not_overwritten()
    {
        Directory.CreateDirectory(_box.Paths.Downloads);
        var mine = Path.Combine(_box.Paths.Downloads, "f.zip");
        File.WriteAllText(mine, "mine");
        var path = await new DownloadService(new HttpClient(new FakeHttp(r => Serve(r)))).DownloadAsync(Asset(), _box.Paths.Downloads, null, _box.Log, CancellationToken.None);
        Assert.Equal("mine", File.ReadAllText(mine));
        Assert.Equal(_content, File.ReadAllBytes(path));
    }
}
