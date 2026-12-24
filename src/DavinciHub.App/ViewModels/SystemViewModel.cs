using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DavinciHub.App.Services;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Profiles;
using DavinciHub.Core.Releases;

namespace DavinciHub.App.ViewModels;

/// <summary>What a card can ask the application to do with its system.</summary>
public sealed record SystemActions(Action<SystemViewModel> Select, Action<SystemViewModel> Install, Func<SystemViewModel, string, Task> Downloaded);

/// <summary>One released version in the list of a system.</summary>
public sealed class ReleaseViewModel(ReleaseInfo release, bool isLatest)
{
    public ReleaseInfo Release => release;
    public string Version => release.Version;
    public string Date => Format.Date(release.PublishedAt);
    public string Size => Format.Bytes(release.Asset.Size);
    public string FileName => release.Asset.Name;
    public bool IsLatest => isLatest;
}

/// <summary>One operating system: its description, its releases and the download of the archive.</summary>
public sealed partial class SystemViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly IDialogService _dialogs;
    private readonly SystemActions _actions;
    private CancellationTokenSource? _download;

    [ObservableProperty] private bool _isSelected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReleaseMessage), nameof(HasReleaseMessage), nameof(Availability), nameof(HasRelease))]
    private ReleaseLookup? _lookup;

    [ObservableProperty] private IReadOnlyList<ReleaseViewModel> _versions = [];

    /// <summary>The version the user chose; the newest one by default.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Release), nameof(HasRelease), nameof(Version), nameof(ReleaseDate), nameof(ArchiveSize), nameof(ArchiveName), nameof(ReleaseNotes), nameof(DownloadText), nameof(Availability), nameof(IsAvailable), nameof(VersionLine))]
    [NotifyCanExecuteChangedFor(nameof(DownloadCommand))]
    private ReleaseViewModel? _selectedVersion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Availability), nameof(VersionLine))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChooseVersion))]
    [NotifyCanExecuteChangedFor(nameof(DownloadCommand))]
    private bool _isDownloading;

    [ObservableProperty] private double _downloadFraction;
    [ObservableProperty] private string _downloadStatus = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDownloadError))]
    private string _downloadError = "";

    public SystemViewModel(OsProfile profile, AppServices services, IDialogService dialogs, SystemActions actions)
    {
        Profile = profile;
        _services = services;
        _dialogs = dialogs;
        _actions = actions;
        var accent = Color.Parse(profile.Accent);
        Accent = new SolidColorBrush(accent);
        Tint = new SolidColorBrush(accent, 0.16);
        Glow = CreateGlow(accent);
    }

    public OsProfile Profile { get; }
    public string Name => Profile.Name;
    public string Description => Profile.Description.ToString();
    public string? IconPath => Profile.IconPath;
    public string Platform => $"{Profile.BaseSystem} · {Profile.Architecture}";
    public string BaseSystem => Profile.BaseSystem;
    /// <summary>Family and desktop, or family and base for a system without a desktop of its own.</summary>
    public string Kind => $"{FamilyName} · {(Profile.Desktop.Length > 0 ? Profile.Desktop : Profile.BaseSystem)}";
    public string FamilyName => FamilyTitle(Profile.Family);
    public IBrush Accent { get; }
    public IBrush Tint { get; }

    /// <summary>A faint light in the brand colour behind the card.</summary>
    public IBrush Glow { get; }

    /// <summary>What can be done with the system right now, from its profile and the answer of GitHub.</summary>
    public string Availability => IsLocked ? Loc.T("Только проверка архива", "Archive verification only")
        : IsLoading && Lookup is null ? Loc.T("Запрос версий…", "Loading versions…")
        : HasRelease ? Loc.T("Доступна", "Available")
        : Loc.T("Установка из ZIP", "Install from a ZIP");
    public bool IsAvailable => HasRelease && !IsLocked;
    public string VersionLine => Release is { } r ? $"{r.Version} · {Format.Date(r.PublishedAt)} · {Format.Bytes(r.Asset.Size)}"
        : IsLoading ? "…" : Loc.T("Публичного релиза нет", "No public release");
    public string InstallText => IsLocked ? Loc.T("Открыть", "Open") : Loc.T("Установить", "Install");
    public string Desktop => Profile.Desktop;
    public IReadOnlyList<string> Notes => Profile.Notes.Select(n => n.ToString()).ToArray();
    public bool HasNotes => Profile.Notes.Count > 0;

    public bool IsLocked => !Profile.Scenario.IsVerified;
    public string LockReason => Profile.Scenario.LockReason?.ToString() ?? "";

    public bool CanChooseVersion => !IsDownloading;
    public ReleaseInfo? Release => SelectedVersion?.Release;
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

    public static string FamilyTitle(OsFamily family) => family switch
    {
        OsFamily.Linux => "Linux",
        OsFamily.Android => Loc.T("Android-прошивки", "Android ROMs"),
        _ => Loc.T("Альтернативные ОС", "Alternative systems")
    };

    [RelayCommand]
    private void Select() => _actions.Select(this);

    [RelayCommand]
    private void Install() => _actions.Install(this);

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync()
    {
        IsLoading = true;
        try
        {
            _services.Log.Info(Loc.T($"Запрос релизов {Profile.Repository}", $"Reading releases of {Profile.Repository}"));
            Lookup = await _services.Releases.FindAsync(Profile, CancellationToken.None);
            var chosen = SelectedVersion?.Release.Tag;
            Versions = Lookup.Known.Select((r, i) => new ReleaseViewModel(r, i == 0)).ToArray();
            SelectedVersion = Versions.FirstOrDefault(v => v.Release.Tag == chosen) ?? Versions.FirstOrDefault();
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
            await _actions.Downloaded(this, path);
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

    private static IBrush CreateGlow(Color colour) => new RadialGradientBrush
    {
        Center = new RelativePoint(1, 0, RelativeUnit.Relative),
        GradientOrigin = new RelativePoint(1, 0, RelativeUnit.Relative),
        RadiusX = new RelativeScalar(0.95, RelativeUnit.Relative),
        RadiusY = new RelativeScalar(1.25, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.FromArgb(56, colour.R, colour.G, colour.B), 0), new GradientStop(Color.FromArgb(0, colour.R, colour.G, colour.B), 1) }
    };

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
