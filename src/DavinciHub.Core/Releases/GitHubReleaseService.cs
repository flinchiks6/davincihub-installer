using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Profiles;

namespace DavinciHub.Core.Releases;

/// <summary>Reads release metadata from the GitHub REST API. Archives are never downloaded here.</summary>
public sealed class GitHubReleaseService
{
    private const int PageSize = 100;
    private const int MaxPages = 5;

    private readonly HttpClient _http;
    private readonly string? _cacheDirectory;
    private readonly string? _token;

    /// <param name="token">Optional. Raises the anonymous limit of 60 requests per hour and gives access to private repositories.</param>
    public GitHubReleaseService(HttpClient http, string? cacheDirectory = null, string? token = null)
    {
        _http = http;
        _cacheDirectory = cacheDirectory;
        _token = string.IsNullOrWhiteSpace(token) ? null : token;
    }

    public static HttpClient CreateHttpClient()
    {
        var http = new HttpClient(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(15), AutomaticDecompression = DecompressionMethods.All })
        {
            // Downloads take minutes; requests and stalled transfers have their own time limits.
            Timeout = Timeout.InfiniteTimeSpan
        };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("DavinciHUB-Installer", AppInfo.Version));
        return http;
    }

    public async Task<ReleaseLookup> FindAsync(DistroProfile profile, CancellationToken ct)
    {
        try
        {
            var releases = new List<ReleaseInfo>();
            var fromCache = false;
            for (var page = 1; page <= MaxPages; page++)
            {
                var (json, cached) = await GetPageAsync(profile, page, ct);
                fromCache |= cached;
                using var document = JsonDocument.Parse(json);
                releases.AddRange(Select(document.RootElement, profile));
                if (document.RootElement.GetArrayLength() < PageSize) break;
            }

            var ordered = releases.OrderByDescending(r => r.PublishedAt).ToArray();
            if (ordered.Length == 0)
                return new ReleaseLookup(ReleaseLookupStatus.NoRelease, ordered,
                    Loc.T("В репозитории пока нет релиза с прошивкой.", "The repository has no firmware release yet."));
            return new ReleaseLookup(ReleaseLookupStatus.Available, ordered,
                fromCache ? Loc.T("GitHub недоступен, показаны сохранённые данные.", "GitHub is unreachable; showing saved data.") : "", fromCache);
        }
        catch (LookupException e)
        {
            return new ReleaseLookup(e.Status, [], e.Message);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return new ReleaseLookup(ReleaseLookupStatus.NetworkError, [],
                Loc.T($"Ответ GitHub не удалось разобрать: {e.Message}", $"The GitHub response could not be parsed: {e.Message}"));
        }
    }

    private async Task<(string Json, bool FromCache)> GetPageAsync(DistroProfile profile, int page, CancellationToken ct)
    {
        var cache = _cacheDirectory is null ? null : Path.Combine(_cacheDirectory, $"releases-{profile.Id}-{page}.json");
        var cached = ReadCache(cache, profile.Repository);

        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{profile.Repository}/releases?per_page={PageSize}&page={page}");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        if (_token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        // A 304 answer does not count against the hourly limit.
        if (cached is not null) request.Headers.TryAddWithoutValidation("If-None-Match", cached.ETag);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            using var response = await _http.SendAsync(request, timeout.Token);
            if (response.StatusCode == HttpStatusCode.NotModified && cached is not null) return (cached.Body, false);
            if (response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(timeout.Token);
                WriteCache(cache, new CachedPage(profile.Repository, response.Headers.ETag?.ToString() ?? "", body));
                return (body, false);
            }

            // A repository that became private must not keep showing its old releases.
            if (response.StatusCode is HttpStatusCode.NotFound)
                throw new LookupException(ReleaseLookupStatus.RepositoryUnavailable, Loc.T(
                    $"Репозиторий {profile.Repository} закрыт или не существует (GitHub: 404). Можно выбрать локальный ZIP.",
                    $"Repository {profile.Repository} is private or does not exist (GitHub: 404). You can select a local ZIP."));

            if (cached is not null) return (cached.Body, true);

            if (IsRateLimited(response))
                throw new LookupException(ReleaseLookupStatus.RateLimited, Loc.T(
                    $"Исчерпан часовой лимит запросов к GitHub API. {ResetHint(response)}",
                    $"The hourly GitHub API limit is exhausted. {ResetHint(response)}"));

            throw new LookupException(ReleaseLookupStatus.NetworkError, Loc.T(
                $"GitHub ответил ошибкой {(int)response.StatusCode}.", $"GitHub answered with error {(int)response.StatusCode}."));
        }
        catch (Exception e) when (e is HttpRequestException or IOException || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            if (cached is not null) return (cached.Body, true);
            var reason = e is OperationCanceledException ? Loc.T("время ожидания истекло", "timed out") : e.Message;
            throw new LookupException(ReleaseLookupStatus.NetworkError, Loc.T($"Нет связи с GitHub: {reason}", $"Cannot reach GitHub: {reason}"));
        }
    }

    private static bool IsRateLimited(HttpResponseMessage response) =>
        response.StatusCode is HttpStatusCode.TooManyRequests ||
        (response.StatusCode is HttpStatusCode.Forbidden && response.Headers.TryGetValues("x-ratelimit-remaining", out var left) && left.FirstOrDefault() == "0");

    private static string ResetHint(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("x-ratelimit-reset", out var values) || !long.TryParse(values.FirstOrDefault(), out var seconds)) return "";
        var time = DateTimeOffset.FromUnixTimeSeconds(seconds).ToLocalTime().ToString("HH:mm");
        return Loc.T($"Попробуйте после {time}.", $"Try again after {time}.");
    }

    private static IEnumerable<ReleaseInfo> Select(JsonElement releases, DistroProfile profile)
    {
        foreach (var release in releases.EnumerateArray())
        {
            if (release.GetProperty("draft").GetBoolean()) continue;
            if (release.GetProperty("prerelease").GetBoolean() && !profile.Release.IncludePrereleases) continue;

            var tag = release.GetProperty("tag_name").GetString() ?? "";
            var match = profile.Release.MatchTag(tag);
            if (!match.Success) continue;

            foreach (var asset in release.GetProperty("assets").EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString() ?? "";
                if (!profile.Release.MatchesAsset(name) || !Patterns.PlainFileName().IsMatch(name)) continue;
                // "uploaded" is the only state in which the file is complete.
                if (asset.TryGetProperty("state", out var state) && state.GetString() != "uploaded") continue;

                var url = new Uri(asset.GetProperty("browser_download_url").GetString()!);
                if (url.Scheme != Uri.UriSchemeHttps || url.Host != "github.com") continue;

                var version = match.Groups["version"];
                yield return new ReleaseInfo(
                    tag,
                    version.Success ? version.Value : tag,
                    release.GetProperty("name").GetString() is { Length: > 0 } title ? title : tag,
                    release.GetProperty("published_at").GetDateTimeOffset(),
                    (release.GetProperty("body").GetString() ?? "").ReplaceLineEndings("\n").Trim(),
                    new Uri(release.GetProperty("html_url").GetString()!),
                    new ReleaseAsset(asset.GetProperty("id").GetInt64(), name, asset.GetProperty("size").GetInt64(), ParseDigest(asset), url,
                        new Uri(asset.GetProperty("url").GetString()!)));
                break;
            }
        }
    }

    private static string? ParseDigest(JsonElement asset)
    {
        const string prefix = "sha256:";
        if (!asset.TryGetProperty("digest", out var digest) || digest.GetString() is not { } text || !text.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var hash = text[prefix.Length..].ToLowerInvariant();
        return hash.Length == 64 ? hash : null;
    }

    private sealed record CachedPage(string Repository, string ETag, string Body);

    private static CachedPage? ReadCache(string? path, string repository)
    {
        if (path is null) return null;
        try
        {
            var page = JsonSerializer.Deserialize<CachedPage>(File.ReadAllText(path));
            return page?.Repository == repository ? page : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static void WriteCache(string? path, CachedPage page)
    {
        if (path is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(page));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The cache only saves API quota; the answer itself is already in hand.
        }
    }

    private sealed class LookupException(ReleaseLookupStatus status, string message) : Exception(message)
    {
        public ReleaseLookupStatus Status { get; } = status;
    }
}
