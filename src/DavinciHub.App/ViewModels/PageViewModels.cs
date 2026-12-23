using CommunityToolkit.Mvvm.ComponentModel;

namespace DavinciHub.App.ViewModels;

public enum Page { Home, Distro, Verify, Install, Complete }

/// <summary>Each page has its own type so that the view is chosen by a data template. All state lives in <see cref="MainViewModel"/>.</summary>
public abstract class PageViewModel(MainViewModel main, Page page)
{
    public MainViewModel Main { get; } = main;
    public Page Page { get; } = page;
}

public sealed class HomePageViewModel(MainViewModel main) : PageViewModel(main, Page.Home);
public sealed class DistroPageViewModel(MainViewModel main) : PageViewModel(main, Page.Distro);
public sealed class VerifyPageViewModel(MainViewModel main) : PageViewModel(main, Page.Verify);
public sealed class InstallPageViewModel(MainViewModel main) : PageViewModel(main, Page.Install);
public sealed class CompletePageViewModel(MainViewModel main) : PageViewModel(main, Page.Complete);

public sealed partial class NavItemViewModel(PageViewModel target, Func<string> title, string icon) : ObservableObject
{
    [ObservableProperty] private bool _isActive;
    [ObservableProperty] private bool _isEnabled;

    public PageViewModel Target => target;
    public string Title => title();
    public string Icon => icon;
}
