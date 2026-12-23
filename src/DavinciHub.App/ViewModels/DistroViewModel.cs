using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DavinciHub.App.Services;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Profiles;
using DavinciHub.Core.Releases;

namespace DavinciHub.App.ViewModels;

/// <summary>One distribution: its description, its latest release and the download of the archive.</summary>
public sealed partial class DistroViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly IDialogService _dialogs;
    private readonly Func<DistroViewModel, string, Task> _downloaded;
    private CancellationTokenSource? _download;

    [ObservableProperty] private bool _isSelected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Release), nameof(HasRelease), nameof(Version), nameof(ReleaseDate), nameof(ArchiveSize), nameof(ArchiveName), nameof(ReleaseNotes),
        nameof(ReleaseMessage), nameof(HasReleaseMessage), nameof(DownloadText))]
    [NotifyCanExecuteChangedFor(nameof(DownloadCommand))]
    private ReleaseLookup? _lookup;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DownloadCommand))]
    private bool _isDownloading;

    [ObservableProperty] private double _downloadFraction;
    [ObservableProperty] private string _downloadStatus = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDownloadError))]
    private string _downloadError = "";

    public DistroViewModel(DistroProfile profile, AppServices services, IDialogService dialogs, Func<DistroViewModel, string, Task> downloaded)
    {
        Profile = profile;
        _services = services;
        _dialogs = dialogs;
        _downloaded = downloaded;
    }

    public DistroProfile Profile { get; }
    public string Name => Profile.Name;
    public string Description => Profile.Description.ToString();
    public string? IconPath => Profile.IconPath;
    public string Platform => $"{Profile.BaseSystem} · {Profile.Architecture}";
    public string Desktop => Profile.Desktop;
    public IReadOnlyList<string> Notes => Profile.Notes.Select(n => n.ToString()).ToArray();
    public bool HasNotes => Profile.Notes.Count > 0;

    public bool IsLocked => !Profile.Scenario.IsVerified;
    public string LockReason => Profile.Scenario.LockReason?.ToString() ?? "";

    public ReleaseInfo? Release => Lookup?.Latest;
    public bool HasRelease => Release is not null;
    public string Version => Release?.Version ?? "—";
    public string ReleaseDate => Release is { } r ? Format.Date(r.PublishedAt) : "—";
    public string ArchiveSize => Release is { } r ? Format.Bytes(r.Asset.Size) : "—";
    public string ArchiveName => Release?.Asset.Name ?? "";
    public string ReleaseNotes => Release is { } r ? PlainText(r.Notes) : "";
    public string ReleaseMessage => Lookup?.Message ?? "";
    public bool HasReleaseMessage => ReleaseMessage.Length > 0;
    public bool HasDownloadError => DownloadError.Length > 0;
    public string DownloadText => Release is { } r ? Loc.T($"Скачать {Format.Bytes(r.Asset.Size)}", $"Download {Format.Bytes(r.Asset.Size)}") : Loc.T("Скачать", "Download");

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync()
    {
        IsLoading = true;
        try
        {
            _services.Log.Info(Loc.T($"Запрос релизов {Profile.Repository}", $"Reading releases of {Profile.Repository}"));
            Lookup = await _services.Releases.FindAsync(Profile, CancellationToken.None);
            if (Release is { } r)
                _services.Log.Success(Loc.T($"{Name}: релиз {r.Tag} от {Format.Date(r.PublishedAt)}, {Format.Bytes(r.Asset.Size)}", $"{Name}: release {r.Tag}, {Format.Date(r.PublishedAt)}, {Format.Bytes(r.Asset.Size)}"));
            if (Lookup.Message.Length > 0) _services.Log.Warning($"{Name}: {Lookup.Message}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private bool CanRefresh => !IsLoading;

    [RelayCommand(CanExecute = nameof(CanDownload))]
    private async Task DownloadAsync()
    {
        if (Release is not { } release) return;
        using var cancellation = _download = new CancellationTokenSource();
        IsDownloading = true;
        DownloadError = "";
        DownloadFraction = 0;
        DownloadStatus = Loc.T("Подключение…", "Connecting…");
        try
        {
            var progress = new Progress<DownloadProgress>(p =>
            {
                DownloadFraction = p.Fraction;
                DownloadStatus = p.Received >= p.Total
                    ? Loc.T("Проверка контрольной суммы…", "Checking the checksum…")
                    : $"{Format.Bytes(p.Received)} / {Format.Bytes(p.Total)}" + (p.BytesPerSecond > 0 ? $" · {Format.Bytes((long)p.BytesPerSecond)}{Loc.T("/с", "/s")}{Remaining(p)}" : "");
            });
            var path = await _services.Downloads.DownloadAsync(release.Asset, _services.Paths.Downloads, progress, _services.Log, cancellation.Token);
            await _downloaded(this, path);
        }
        catch (OperationCanceledException)
        {
            _services.Log.Warning(Loc.T("Загрузка остановлена. Её можно продолжить с того же места.", "Download stopped. It can be resumed from the same place."));
        }
        catch (Exception e) when (e is InstallerException or IOException or UnauthorizedAccessException)
        {
            DownloadError = e.Message;
            if (e is not InstallerException) _services.Log.Error(e.Message);
        }
        finally
        {
            _download = null;
            IsDownloading = false;
        }
    }

    private bool CanDownload => HasRelease && !IsDownloading;

    [RelayCommand]
    private void CancelDownload() => _download?.Cancel();

    [RelayCommand]
    private Task OpenRepositoryAsync() => _dialogs.OpenUrlAsync(Release?.PageUrl ?? new Uri(Profile.RepositoryUrl + "/releases"));

    private static string Remaining(DownloadProgress p) =>
        " · " + Loc.T("осталось ", "") + Format.Duration(TimeSpan.FromSeconds(Math.Round((p.Total - p.Received) / p.BytesPerSecond))) + Loc.T("", " left");

    /// <summary>Release notes are untrusted text: they are shown as plain text, with the most common Markdown removed.</summary>
    private static string PlainText(string markdown)
    {
        var text = MarkdownLink().Replace(markdown, "$1 ($2)");
        text = MarkdownHeading().Replace(text, "");
        return text.Replace("**", "").Replace("`", "");
    }

    [GeneratedRegex(@"\[([^\]\n]+)\]\((https?://[^)\s]+)\)")]
    private static partial Regex MarkdownLink();

    [GeneratedRegex(@"^#{1,6}\s+", RegexOptions.Multiline)]
    private static partial Regex MarkdownHeading();
}
