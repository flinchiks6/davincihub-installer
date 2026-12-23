using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Logging;

namespace DavinciHub.Core.Releases;

public sealed record DownloadProgress(long Received, long Total, double BytesPerSecond)
{
    public double Fraction => Total > 0 ? Math.Min(1, (double)Received / Total) : 0;
}

/// <summary>Downloads a release asset with resume, stall detection and a check against the digest published by GitHub.</summary>
public sealed class DownloadService(HttpClient http, string? token = null)
{
    private const int MaxAttempts = 5;
    private const long SpaceReserve = 256L << 20;
    private readonly string? _token = string.IsNullOrWhiteSpace(token) ? null : token;

    public TimeSpan StallTimeout { get; init; } = TimeSpan.FromSeconds(60);
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(3);

    public async Task<string> DownloadAsync(ReleaseAsset asset, string directory, IProgress<DownloadProgress>? progress, SessionLog log, CancellationToken ct)
    {
        Directory.CreateDirectory(directory);
        var target = Path.Combine(directory, asset.Name);
        // The asset id changes whenever the file is replaced on GitHub, so a stale partial file is never resumed.
        var partial = Path.Combine(directory, $"{asset.Name}.{asset.Id}.part");

        if (File.Exists(target))
        {
            if (await MatchesAsync(target, asset, ct))
            {
                log.Success(Loc.T($"Архив уже скачан: {target}", $"The archive is already downloaded: {target}"));
                return target;
            }
            // Never overwrite a file the user may have placed there.
            target = Path.Combine(directory, $"{Path.GetFileNameWithoutExtension(asset.Name)}-{asset.Id}{Path.GetExtension(asset.Name)}");
            if (File.Exists(target) && await MatchesAsync(target, asset, ct)) return target;
        }

        var existing = File.Exists(partial) ? new FileInfo(partial).Length : 0;
        var free = DiskSpace.GetFree(directory);
        if (free < asset.Size - existing + SpaceReserve)
            throw new InstallerException(Loc.T(
                $"Недостаточно места для загрузки: нужно {Format.Bytes(asset.Size - existing + SpaceReserve)}, свободно {Format.Bytes(free)}.",
                $"Not enough space for the download: {Format.Bytes(asset.Size - existing + SpaceReserve)} needed, {Format.Bytes(free)} free."));

        var stage = log.Stage(Loc.T($"Загрузка {asset.Name}, {Format.Bytes(asset.Size)}", $"Downloading {asset.Name}, {Format.Bytes(asset.Size)}"));
        if (existing > 0) log.Info(Loc.T($"Продолжение с {Format.Bytes(existing)}", $"Resuming from {Format.Bytes(existing)}"));

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await TransferAsync(asset, partial, progress, ct);
                break;
            }
            catch (Exception e) when (!ct.IsCancellationRequested && e is HttpRequestException or IOException or TimeoutException && attempt < MaxAttempts && !IsPermanent(e))
            {
                log.Warning(Loc.T($"Загрузка прервана: {e.Message} Попытка {attempt + 1} из {MaxAttempts}.", $"Download interrupted: {e.Message} Attempt {attempt + 1} of {MaxAttempts}."));
                await Task.Delay(RetryDelay * attempt, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested && e is HttpRequestException or IOException or TimeoutException)
            {
                stage.Failed(e.Message);
                throw new InstallerException(Loc.T($"Не удалось скачать архив: {e.Message}", $"The archive could not be downloaded: {e.Message}"), e);
            }
        }

        if (!await MatchesAsync(partial, asset, ct))
        {
            File.Delete(partial);
            var reason = Loc.T("контрольная сумма не совпала с опубликованной на GitHub, файл удалён", "the checksum differs from the one published on GitHub; the file was deleted");
            stage.Failed(reason);
            throw new InstallerException(Loc.T($"Загрузка повреждена: {reason}.", $"The download is damaged: {reason}."));
        }

        File.Move(partial, target);
        stage.Succeeded(Loc.T($"Архив скачан: {target}", $"Archive downloaded: {target}"));
        if (asset.Sha256 is not null) log.Detail($"SHA-256 {asset.Name}: {asset.Sha256}");
        return target;
    }

    private static bool IsPermanent(Exception e) =>
        e is HttpRequestException { StatusCode: HttpStatusCode.NotFound or HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized };

    private async Task TransferAsync(ReleaseAsset asset, string partial, IProgress<DownloadProgress>? progress, CancellationToken ct)
    {
        await using var file = new FileStream(partial, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read, 1 << 20);
        if (file.Length > asset.Size) file.SetLength(0);
        if (file.Length == asset.Size) return;
        file.Seek(0, SeekOrigin.End);

        using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
        stall.CancelAfter(StallTimeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _token is null ? asset.DownloadUrl : asset.ApiUrl);
            if (_token is not null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
            }
            if (file.Length > 0) request.Headers.Range = new RangeHeaderValue(file.Length, null);

            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stall.Token);
            response.EnsureSuccessStatusCode();
            if (response.StatusCode != HttpStatusCode.PartialContent) file.SetLength(0);
            else if (response.Content.Headers.ContentRange?.From != file.Length) throw new IOException("Unexpected Content-Range.");

            await using var body = await response.Content.ReadAsStreamAsync(stall.Token);
            var buffer = new byte[1 << 17];
            long received = file.Length, sinceReport = 0;
            var clock = Stopwatch.StartNew();
            var speed = 0.0;
            progress?.Report(new DownloadProgress(received, asset.Size, 0));
            while (true)
            {
                stall.CancelAfter(StallTimeout);
                var read = await body.ReadAsync(buffer, stall.Token);
                if (read == 0) break;
                await file.WriteAsync(buffer.AsMemory(0, read), stall.Token);
                received += read;
                sinceReport += read;
                if (received > asset.Size) throw new IOException("The server sent more data than announced.");
                if (clock.ElapsedMilliseconds < 250) continue;

                var current = sinceReport / clock.Elapsed.TotalSeconds;
                speed = speed == 0 ? current : speed * 0.8 + current * 0.2;
                progress?.Report(new DownloadProgress(received, asset.Size, speed));
                sinceReport = 0;
                clock.Restart();
            }
            if (received != asset.Size)
                throw new IOException(Loc.T($"получено {Format.Bytes(received)} из {Format.Bytes(asset.Size)}.", $"received {Format.Bytes(received)} of {Format.Bytes(asset.Size)}."));
            progress?.Report(new DownloadProgress(received, asset.Size, speed));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException(Loc.T("сервер перестал отвечать.", "the server stopped responding."));
        }
    }

    private static async Task<bool> MatchesAsync(string path, ReleaseAsset asset, CancellationToken ct)
    {
        if (new FileInfo(path).Length != asset.Size) return false;
        if (asset.Sha256 is null) return true;
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan | FileOptions.Asynchronous);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, ct)) == asset.Sha256;
    }
}
