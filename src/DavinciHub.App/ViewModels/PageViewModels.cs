using CommunityToolkit.Mvvm.ComponentModel;

namespace DavinciHub.App.ViewModels;

/// <summary>The pages from <see cref="Version"/> to <see cref="Complete"/> are the steps of an installation, in order.</summary>
public enum Page { Home, Systems, Diagnostics, Settings, About, Version, Device, Check, Confirm, Install, Complete }

/// <summary>Each page has its own type so that the view is chosen by a data template. The state lives in <see cref="MainViewModel"/>.</summary>
public abstract class PageViewModel(MainViewModel main, Page page)
{
    public MainViewModel Main { get; } = main;
    public Page Page { get; } = page;
    public bool IsSetup => Page >= Page.Version;
}

public sealed class HomePageViewModel(MainViewModel main) : PageViewModel(main, Page.Home);
public sealed class SystemsPageViewModel(MainViewModel main) : PageViewModel(main, Page.Systems);
public sealed class DiagnosticsPageViewModel(MainViewModel main) : PageViewModel(main, Page.Diagnostics);
public sealed class SettingsPageViewModel(MainViewModel main) : PageViewModel(main, Page.Settings);
public sealed class AboutPageViewModel(MainViewModel main) : PageViewModel(main, Page.About);
public sealed class VersionPageViewModel(MainViewModel main) : PageViewModel(main, Page.Version);
public sealed class DevicePageViewModel(MainViewModel main) : PageViewModel(main, Page.Device);
public sealed class CheckPageViewModel(MainViewModel main) : PageViewModel(main, Page.Check);
public sealed class ConfirmPageViewModel(MainViewModel main) : PageViewModel(main, Page.Confirm);
public sealed class InstallPageViewModel(MainViewModel main) : PageViewModel(main, Page.Install);
public sealed class CompletePageViewModel(MainViewModel main) : PageViewModel(main, Page.Complete);

public sealed partial class NavItemViewModel(PageViewModel target, Func<string> title, string icon) : ObservableObject
{
    [ObservableProperty] private bool _isActive;
    [ObservableProperty] private bool _isEnabled = true;

    public PageViewModel Target => target;
    public string Title => title();
    public string Icon => icon;
}

/// <summary>One of the seven steps shown above the installation pages.</summary>
public sealed partial class StepViewModel(int number, Page page, Func<string> title) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBeforeDone))]
    private bool _isCurrent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBeforeDone), nameof(IsPassed), nameof(IsNumberVisible))]
    private bool _isDone;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBeforeDone), nameof(IsPassed), nameof(IsNumberVisible))]
    private bool _isFailed;

    /// <summary>The step can be opened with a click.</summary>
    [ObservableProperty] private bool _isReachable;

    public Page Page => page;
    public string Number => number.ToString();
    public string Title => title();
    public bool IsNumberVisible => !IsDone && !IsFailed;

    /// <summary>The line on the left belongs to the way already covered.</summary>
    public bool IsBeforeDone => IsCurrent || IsDone || IsFailed;

    /// <summary>The line on the right belongs to it too. A failed step still leads to the result.</summary>
    public bool IsPassed => IsDone || IsFailed;
    public bool HasPrevious => number > 1;
    public bool HasNext => number < 7;
}

/// <summary>Systems of one family on the page with all systems.</summary>
public sealed record SystemFamilyViewModel(string Title, IReadOnlyList<SystemViewModel> Systems);
