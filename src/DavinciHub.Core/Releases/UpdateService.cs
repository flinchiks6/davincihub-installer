using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using DavinciHub.Core.Infrastructure;

namespace DavinciHub.Core.Releases;

public enum UpdateStatus { UpToDate, Available, Unavailable }

/// <param name="Reason">Why the check was not possible, in the current language; null otherwise.</param>
public sealed record UpdateInfo(UpdateStatus Status, string Version = "", Uri? PageUrl = null, Func<string>? Reason = null)
{
    public string Message => Reason?.Invoke() ?? "";
}

/// <summary>Compares this version with the latest release of the application. It never downloads or replaces anything.</summary>
public sealed class UpdateService(HttpClient http, string? token = null)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    public async Task<UpdateInfo> CheckAsync(CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{AppInfo.Repository}/releases/latest");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        if (!string.IsNullOrWhiteSpace(token)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        try
        {
            using var response = await http.SendAsync(request, timeout.Token);
            var status = (int)response.StatusCode;
            if (response.StatusCode == HttpStatusCode.NotFound)
                return Unavailable(() => Loc.T("Страница релизов закрыта или на ней ещё ничего нет (GitHub: 404).", "The releases page is private or still empty (GitHub: 404)."));
            if (!response.IsSuccessStatusCode)
                return Unavailable(() => Loc.T($"GitHub ответил ошибкой {status}.", $"GitHub answered with error {status}."));

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            var tag = document.RootElement.GetProperty("tag_name").GetString() ?? "";
            var page = new Uri(document.RootElement.GetProperty("html_url").GetString() ?? "");
            if (page.Scheme != Uri.UriSchemeHttps || page.Host != "github.com" || Parse(tag) is not { } latest || Parse(AppInfo.Version) is not { } current)
                return Unavailable(() => Loc.T($"Непонятный номер версии: {tag}", $"Unknown version number: {tag}"));
            return new UpdateInfo(latest > current ? UpdateStatus.Available : UpdateStatus.UpToDate, tag.TrimStart('v'), page);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Unavailable(() => Loc.T("GitHub не ответил вовремя.", "GitHub did not answer in time."));
        }
        catch (Exception e) when (e is HttpRequestException or IOException)
        {
            return Unavailable(() => Loc.T($"Нет связи с GitHub: {e.Message}", $"Cannot reach GitHub: {e.Message}"));
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or UriFormatException)
        {
            return Unavailable(() => Loc.T($"Ответ GitHub не удалось разобрать: {e.Message}", $"The GitHub response could not be parsed: {e.Message}"));
        }
    }

    private static UpdateInfo Unavailable(Func<string> reason) => new(UpdateStatus.Unavailable, Reason: reason);

    private static Version? Parse(string text) => Version.TryParse(text.TrimStart('v'), out var version) ? version : null;
}
