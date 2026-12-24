using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DavinciHub.App.Components;
using DavinciHub.App.Controls;
using DavinciHub.App.Services;
using DavinciHub.App.ViewModels;
using DavinciHub.App.Views;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Logging;
using DavinciHub.Core.Profiles;

[assembly: AvaloniaTestApplication(typeof(DavinciHub.Tests.TestAppBuilder))]

namespace DavinciHub.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App.App>()
        .UseSkia().WithInterFont().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

/// <summary>Drives the real window, views and services; only the phone and GitHub are imitated.</summary>
public sealed class UiTests : IDisposable
{
    private static readonly string[] AllWrites = ["erase dtbo", "flash boot uboot.img", "flash cache esp.img", "flash userdata rootfs.img"];

    private readonly Sandbox _box = new();
    private readonly FakeFastboot _phone = new();
    private readonly Dialogs _dialogs = new();
    private AppServices _services;
    private MainWindow _window;

    public UiTests()
    {
        _services = _box.Services(_phone, FakeHttp.GitHub());
        _window = new MainWindow(_services, _dialogs);
    }

    private MainViewModel Model => _window.ViewModel!;

    public void Dispose()
    {
        _window.Close();
        _services.Dispose();
        _box.Dispose();
        ThemeService.Apply(AppTheme.Dark);
    }

    private void Restart(FakeHttp? http = null, string? systems = null, string language = "en")
    {
        _window.Close();
        _services.Dispose();
        _services = _box.Services(_phone, http ?? FakeHttp.GitHub(), systems, language);
        _window = new MainWindow(_services, _dialogs);
    }

    private void Open(Page page) => Model.OpenPageCommand.Execute(page);

    // ---- Installation -----------------------------------------------------------------------------------------------

    [AvaloniaFact]
    public async Task Whole_installation_from_the_home_screen_to_the_result()
    {
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood && Model.Systems.All(d => d.Lookup is not null));
        Assert.Equal(Page.Home, Model.CurrentPage.Page);
        Assert.Equal("0.1.0", Model.Systems[0].Version);
        await SnapAsync("en-1-home");

        // Step 1 is the choice of the system, the card opens step 2.
        Open(Page.Systems);
        Model.Systems[0].InstallCommand.Execute(null);
        Assert.Equal(Page.Version, Model.CurrentPage.Page);
        Assert.True(Model.IsSetup);
        Assert.True(Model.Navigation[1].IsActive);
        await SnapAsync("en-2-version");

        _dialogs.Zip = _box.Zip();
        await Model.PickZipCommand.ExecuteAsync(null);
        await UntilAsync(() => Model.IsDeviceReady && !Model.IsCheckingDevice);
        Assert.Equal(Page.Check, Model.CurrentPage.Page);
        Assert.True(Model.IsArchiveValid);
        AssertChecksShown();
        await SnapAsync("en-4-check");

        // Opening the plan writes nothing; without the check box nothing can begin.
        Model.OpenConfirmCommand.Execute(null);
        Assert.Equal(Page.Confirm, Model.CurrentPage.Page);
        Assert.False(Model.ConfirmInstallCommand.CanExecute(null));
        Assert.Empty(_phone.Writes);
        await SnapAsync("en-5-confirm");

        _phone.Delay = TimeSpan.FromMilliseconds(250);
        Model.IsRiskAccepted = true;
        var installation = Model.ConfirmInstallCommand.ExecuteAsync(null);
        Assert.Equal(6, Model.Stages.Count);
        await UntilAsync(() => Model.InstallFraction > 0.6);
        Assert.Equal(Page.Install, Model.CurrentPage.Page);
        Assert.True(Model.IsInstalling);
        Assert.False(Model.CancelInstallCommand.CanExecute(null));
        Assert.False(Model.PickZipCommand.CanExecute(null));
        Assert.All(Model.Navigation, n => Assert.False(n.IsEnabled));
        Assert.All(Model.Steps, s => Assert.False(s.IsReachable));
        foreach (var page in Enum.GetValues<Page>()) Open(page);
        Assert.Equal(Page.Install, Model.CurrentPage.Page);
        _window.Close();
        Assert.True(_window.IsVisible, "The window must stay open while a partition is being written.");
        await SnapAsync("en-6-install");
        await installation;

        Assert.True(Model.IsSuccess, Model.ResultText);
        Assert.Equal(Page.Complete, Model.CurrentPage.Page);
        Assert.Equal(AllWrites, _phone.Writes);
        Assert.False(Model.CanStart);
        Assert.False(Model.IsRiskAccepted);
        Assert.All(Model.Steps, s => Assert.True(s.IsDone || s.IsCurrent));
        await SnapAsync("en-7-complete");

        Assert.True(Model.RebootPhoneCommand.CanExecute(null));
        await Model.RebootPhoneCommand.ExecuteAsync(null);
        Assert.Equal("reboot", _phone.Writes[^1]);
        Assert.False(Model.RebootPhoneCommand.CanExecute(null));

        // The events of the session, newest first.
        var titles = Model.Activity.Items.Select(i => i.Title).Reverse().ToArray();
        Assert.Equal(["Application started", "Xiaomi Mi 9T is connected in Fastboot", "Archive selected", "Archive verified", "The phone is compatible and ready",
            "Installation of Ubuntu-Davinci GNOME started", "Ubuntu-Davinci GNOME is installed"], titles);
    }

    [AvaloniaFact]
    public async Task Fastboot_error_is_shown_as_a_failure_and_can_be_retried()
    {
        _phone.Answers["flash userdata"] = (1, ["Sending sparse 'userdata' 1/3 (786428 KB)          FAILED (Write to device failed (No such device))", "fastboot: error: Command failed"]);
        _window.Show();
        await InstallAsync(_box.Zip());

        Assert.True(Model.IsFailure);
        Assert.False(Model.IsSuccess);
        Assert.False(Model.RebootPhoneCommand.CanExecute(null));
        Assert.True(Model.Steps[5].IsFailed);
        Assert.Contains(_services.Log.Snapshot(), e => e.Level == LogLevel.Error && e.Message.Contains("No such device"));
        Assert.True(Model.Activity.Items[0].IsError);
        await SnapAsync("failure");

        // Consent and the device check do not survive the attempt.
        _phone.Answers.Clear();
        Assert.True(Model.CanRetry);
        Open(Page.Check);
        await UntilAsync(() => Model.CanStart && !Model.IsCheckingDevice);
        Model.OpenConfirmCommand.Execute(null);
        Assert.False(Model.ConfirmInstallCommand.CanExecute(null));
        Model.IsRiskAccepted = true;
        await Model.ConfirmInstallCommand.ExecuteAsync(null);
        Assert.True(Model.IsSuccess, Model.ResultText);
    }

    [AvaloniaFact]
    public async Task Consent_is_not_carried_over_to_another_visit()
    {
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood);
        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.CanStart);
        Model.OpenConfirmCommand.Execute(null);
        Model.IsRiskAccepted = true;
        Assert.True(Model.ConfirmInstallCommand.CanExecute(null));

        Model.BackCommand.Execute(null);
        Assert.Equal(Page.Check, Model.CurrentPage.Page);
        Assert.False(Model.IsRiskAccepted);
        Model.IsRiskAccepted = true;
        Assert.False(Model.ConfirmInstallCommand.CanExecute(null), "Writing may only start from the page with the plan.");
        Assert.Empty(_phone.Writes);
    }

    [AvaloniaFact]
    public async Task Unplugged_phone_leaves_the_confirmation()
    {
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood);
        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.CanStart);
        Model.OpenConfirmCommand.Execute(null);
        Model.IsRiskAccepted = true;

        _phone.Serial = null;
        await Model.RecheckCommand.ExecuteAsync(null);
        Assert.Equal(Page.Check, Model.CurrentPage.Page);
        Assert.False(Model.CanStart);
        Assert.False(Model.IsRiskAccepted);
        Assert.Null(Model.Plan);
        Assert.Equal("Phone disconnected", Model.Activity.Items.First(i => !i.IsWarning).Title);
    }

    [AvaloniaFact]
    public async Task Archive_is_verified_while_the_phone_is_being_connected()
    {
        _phone.Serial = null;
        _window.Show();
        await UntilAsync(() => Model.Connection.IsIdle && Model.Connection.Link == "Not connected");
        Assert.Equal("—", Model.Connection.Model);
        Model.UseZip(_box.Zip());
        Assert.Equal(Page.Device, Model.CurrentPage.Page);
        await UntilAsync(() => Model.IsArchiveValid);
        Assert.Null(Model.DeviceReport);
        await SnapAsync("en-3-device");

        _phone.Serial = "7a1b2c3d";
        await Model.RecheckCommand.ExecuteAsync(null);
        await UntilAsync(() => Model.IsDeviceReady && !Model.IsCheckingDevice);
        Assert.Equal(Page.Device, Model.CurrentPage.Page);
        Open(Page.Check);
        AssertChecksShown();
        Assert.True(Model.CanStart);
    }

    [AvaloniaFact]
    public async Task Android_phone_is_recognised_without_guessing_the_bootloader()
    {
        _phone.Serial = null;
        _phone.Android = "7a1b2c3d";
        _window.Show();
        await UntilAsync(() => Model.Connection.CanRebootToFastboot);
        Assert.Equal("Xiaomi Mi 9T", Model.Connection.Model);
        Assert.Equal("Android", Model.Connection.Mode);
        Assert.Equal("Shown in Fastboot", Model.Connection.Bootloader);
        Assert.Equal("Fastboot required", Model.Connection.Readiness);
        await SnapAsync("android-home");

        await Model.RebootToFastbootCommand.ExecuteAsync(null);
        await UntilAsync(() => Model.Connection.IsGood);
        Assert.Equal("Unlocked", Model.Connection.Bootloader);
        Assert.Empty(_phone.Writes);
    }

    [AvaloniaFact]
    public async Task Damaged_archive_blocks_the_installation()
    {
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood);
        Model.UseZip(_box.Zip(f => f.WrongSums["rootfs.img"] = new string('0', 64)));
        await UntilAsync(() => Model.IsArchiveInvalid);
        Assert.False(Model.OpenConfirmCommand.CanExecute(null));
        Assert.False(Model.Steps[4].IsReachable);
        Open(Page.Confirm);
        Assert.Equal(Page.Check, Model.CurrentPage.Page);
        Assert.Null(Model.DeviceReport);
        AssertChecksShown();
        Assert.Equal("SHA-256 rootfs.img", Model.ArchiveChecks[0].Title);
        Assert.True(Model.ArchiveChecks[0].IsFailed);
        await SnapAsync("damaged");
    }

    [AvaloniaFact]
    public async Task Wrong_phone_blocks_the_installation()
    {
        _phone.Product = "raphael";
        _window.Show();
        await UntilAsync(() => Model.Connection.IsAttention);
        Assert.Equal("Another device", Model.Connection.DeviceName);
        Assert.Equal("Not supported", Model.Connection.Model);
        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.DeviceReport is not null);
        Assert.True(Model.IsDeviceRejected);
        Assert.False(Model.CanStart);
        Assert.False(Model.OpenConfirmCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public async Task Arch_is_installed_from_its_archive()
    {
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood && Model.Systems.All(d => d.Lookup is not null));
        Assert.Equal("0.1.0", Model.Systems[1].Version);
        Assert.False(Model.Systems[1].IsLocked);

        // The name of the archive selects the system.
        Model.UseZip(_box.Zip(name: "Arch-Davinci-9.9.9.zip"));
        await UntilAsync(() => Model.CanStart && !Model.IsCheckingDevice);
        Assert.Equal("arch-davinci-kde", Model.SelectedSystem!.Profile.Id);
        Assert.Equal("Passed", Model.ArchiveChecks.Single(c => c.Result.Id == "compatibility").Result.Status.ToString());
        Open(Page.Version);
        await SnapAsync("arch-version");
        Open(Page.Check);
        Model.OpenConfirmCommand.Execute(null);
        Assert.Empty(_phone.Writes);
        Model.IsRiskAccepted = true;
        await Model.ConfirmInstallCommand.ExecuteAsync(null);
        Assert.True(Model.IsSuccess, Model.ResultText);
        Assert.Equal(AllWrites, _phone.Writes);
    }

    [AvaloniaFact]
    public async Task Archive_of_another_system_gives_a_warning()
    {
        _window.Show();
        Model.Systems[1].SelectCommand.Execute(null);
        Model.UseZip(_box.Zip(name: "renamed.zip"));
        await UntilAsync(() => Model.ArchiveReport is not null);
        Assert.Equal("arch-davinci-kde", Model.SelectedSystem!.Profile.Id);
        Assert.True(Model.ArchiveChecks.Single(c => c.Result.Id == "compatibility").IsWarning);
    }

    [AvaloniaFact]
    public async Task Another_system_does_not_keep_the_archive_of_the_first_one()
    {
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood);
        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.CanStart);
        Model.Systems[1].SelectCommand.Execute(null);
        Assert.False(Model.HasZip);
        Assert.False(Model.CanStart);
        Assert.Null(Model.ArchiveReport);
        Assert.False(Model.ContinueSessionCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public async Task Locked_system_is_verified_but_cannot_be_flashed()
    {
        Restart(systems: _box.LockedCatalog());
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood);
        Model.UseZip(_box.Zip(name: "Arch-Davinci-9.9.9.zip"));
        await UntilAsync(() => Model.DeviceReport is not null && !Model.IsCheckingDevice);
        Assert.True(Model.IsArchiveValid);
        Assert.True(Model.IsLocked);
        Assert.False(Model.CanStart);
        Assert.False(Model.OpenConfirmCommand.CanExecute(null));
        Assert.Null(Model.Plan);
        Assert.Empty(_phone.Writes);
        await SnapAsync("locked");
    }

    [AvaloniaFact]
    public async Task Another_archive_replaces_the_one_being_verified()
    {
        _window.Show();
        Model.UseZip(_box.Zip(f => f.WrongSums["uboot.img"] = new string('0', 64), "first.zip"));
        Model.UseZip(_box.Zip(name: "second.zip"));
        await UntilAsync(() => Model.IsDeviceReady);
        Assert.Equal("second.zip", Model.ZipName);
        Assert.EndsWith("second.zip", Model.ArchiveReport!.ZipPath);
    }

    [AvaloniaFact]
    public async Task Left_installation_can_be_continued_from_any_page()
    {
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood);
        Assert.False(Model.ContinueSessionCommand.CanExecute(null));
        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.CanStart);
        Model.GoHomeCommand.Execute(null);
        Assert.True(Model.IsSessionElsewhere);
        Assert.Equal("Ready to install", Model.SessionText);
        Model.ContinueSessionCommand.Execute(null);
        Assert.Equal(Page.Check, Model.CurrentPage.Page);
        Assert.True(Model.CanStart);
    }

    // ---- Systems ----------------------------------------------------------------------------------------------------

    [AvaloniaFact]
    public async Task Only_existing_systems_are_offered()
    {
        _window.Show();
        await UntilAsync(() => Model.Systems.All(d => d.Lookup is not null));
        Open(Page.Systems);
        Assert.Equal(["Linux"], Model.Families.Select(f => f.Title));
        Assert.Equal(["Android ROMs", "Alternative systems"], Model.PlannedFamilies);
        await SnapAsync("en-systems");
        Assert.Equal(Model.Systems.Count, _window.GetVisualDescendants().OfType<OperatingSystemCard>().Count(c => c.IsEffectivelyVisible));
        Assert.All(Model.Systems, s => Assert.True(s.IsAvailable));
    }

    [AvaloniaFact]
    public async Task Mouse_selects_a_system_and_its_button_opens_the_installation()
    {
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood && Model.Systems.All(d => d.Lookup is not null));
        await SnapAsync("mouse-home");
        Click(_window.GetVisualDescendants().OfType<Sidebar>().Single().GetVisualDescendants().OfType<Button>().First(b => b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Operating systems")));
        Assert.Equal(Page.Systems, Model.CurrentPage.Page);
        await SnapAsync("mouse-systems");

        Button Card() => _window.GetVisualDescendants().OfType<OperatingSystemCard>().Single(c => c.IsEffectivelyVisible && c.DataContext == Model.Systems[1]).FindDescendantOfType<Button>()!;
        Assert.Same(Model.Systems[0], Model.SelectedSystem);
        Click(Card(), new Point(60, 100));
        Assert.Same(Model.Systems[1], Model.SelectedSystem);
        Assert.Equal(Page.Systems, Model.CurrentPage.Page);

        Model.Systems[0].SelectCommand.Execute(null);
        Click(Card().GetVisualDescendants().OfType<Button>().Single());
        Assert.Same(Model.Systems[1], Model.SelectedSystem);
        Assert.Equal(Page.Version, Model.CurrentPage.Page);
    }

    private void Click(Control control, Point? at = null)
    {
        var point = control.TranslatePoint(at ?? new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), _window)!.Value;
        _window.MouseMove(point);
        _window.MouseDown(point, MouseButton.Left);
        _window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    // ---- Diagnostics ------------------------------------------------------------------------------------------------

    [AvaloniaFact]
    public async Task Diagnostics_run_every_test_and_write_a_report()
    {
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood && Model.Systems.All(d => d.Lookup is not null));
        Open(Page.Diagnostics);
        var items = Model.Diagnostics.Groups.SelectMany(g => g.Items).ToArray();
        Assert.Equal(["adb", "fastboot", "space", "connection", "files", "image", "report"], items.Select(i => i.Test.Id));
        Assert.All(items, i => Assert.True(i.IsWaiting));

        await Model.Diagnostics.RunAllCommand.ExecuteAsync(null);
        Assert.All(items[..4], i => Assert.True(i.IsPassed, $"{i.Title}: {i.Detail}"));
        Assert.All(items[4..6], i => Assert.True(i.IsSkipped));
        Assert.True(items[6].IsPassed);
        var report = File.ReadAllText(Model.Diagnostics.ReportPath!);
        Assert.Contains("system: ubuntu-davinci-gnome", report);
        Assert.Contains("Phone connection: davinci, 7a1b2c3d", report);
        Assert.Contains("== Session log", report);

        // A selected archive is examined as well.
        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.CanStart);
        Open(Page.Diagnostics);
        await Model.Diagnostics.RunAllCommand.ExecuteAsync(null);
        Assert.True(items[4].IsPassed, items[4].Detail);
        // The archive of the test is sound but is not an official release, which must be said.
        Assert.True(items[5].IsWarning, items[5].Detail);
        Assert.Contains("official release", items[5].Detail);
        Assert.True(items[6].IsPassed);
        Assert.Empty(_phone.Writes);
        await SnapAsync("en-diagnostics");

        // The log follows its last line without moving the page, and its lines do not lie on each other.
        var log = _window.GetVisualDescendants().OfType<LogPanel>().Single(l => l.IsEffectivelyVisible);
        var page = log.FindAncestorOfType<ScrollViewer>()!;
        Assert.Equal(0, page.Offset.Y);
        page.ScrollToEnd();
        await SnapAsync("en-diagnostics-log");
        var lines = log.GetVisualDescendants().OfType<ListBoxItem>().Where(i => i.IsVisible).OrderBy(i => i.Bounds.Y).ToArray();
        Assert.Same(Model.Log.Lines[^1], lines[^1].DataContext);
        Assert.All(lines.Zip(lines.Skip(1)), p => Assert.True(p.First.Bounds.Bottom <= p.Second.Bounds.Y + 0.5, $"{p.First.Bounds} {p.Second.Bounds}"));
        await Model.Diagnostics.CopyReportCommand.ExecuteAsync(null);
        Assert.Contains("== Tests", _dialogs.Copied);
    }

    [AvaloniaFact]
    public async Task Diagnostics_show_what_is_wrong()
    {
        _phone.Unlocked = "no";
        _window.Show();
        await UntilAsync(() => Model.Connection.IsAttention);
        Open(Page.Diagnostics);
        await Model.Diagnostics.RunAllCommand.ExecuteAsync(null);
        var connection = Model.Diagnostics.Groups.SelectMany(g => g.Items).Single(i => i.Test.Id == "connection");
        Assert.True(connection.IsFailed);
        Assert.Contains("locked", connection.Detail);
        Assert.Equal("Errors: 1", Model.Diagnostics.Summary);
        await SnapAsync("diagnostics-problem");

        _phone.Unlocked = "yes";
        await connection.RunCommand.ExecuteAsync(null);
        Assert.True(connection.IsPassed);
        Assert.Equal("No errors found", Model.Diagnostics.Summary);
    }

    // ---- Settings ---------------------------------------------------------------------------------------------------

    [AvaloniaFact]
    public async Task Theme_is_applied_and_saved()
    {
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood && Model.Systems.All(d => d.Lookup is not null));
        Assert.Equal(ThemeVariant.Dark, _window.ActualThemeVariant);
        Open(Page.Settings);
        await SnapAsync("en-settings");
        Model.Settings.ThemeIndex = 1;
        Assert.Equal(ThemeVariant.Light, _window.ActualThemeVariant);
        Assert.Equal("light", AppSettings.Load(_box.Paths.SettingsFile).Theme);
        await SnapAsync("light-settings");
        Model.GoHomeCommand.Execute(null);
        await SnapAsync("light-1-home");
        Open(Page.Version);
        await SnapAsync("light-2-version");
        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.CanStart && !Model.IsCheckingDevice);
        await SnapAsync("light-4-check");
        Model.OpenConfirmCommand.Execute(null);
        await SnapAsync("light-5-confirm");
        _phone.Delay = TimeSpan.FromMilliseconds(250);
        Model.IsRiskAccepted = true;
        var installation = Model.ConfirmInstallCommand.ExecuteAsync(null);
        await UntilAsync(() => Model.InstallFraction > 0.6);
        await SnapAsync("light-6-install");
        await installation;
        Open(Page.About);
        await SnapAsync("light-about");
        Model.Settings.ThemeIndex = 0;
        Assert.Equal(ThemeVariant.Dark, _window.ActualThemeVariant);
    }

    [AvaloniaFact]
    public async Task Working_directory_is_used_and_kept_until_it_is_reset()
    {
        _window.Show();
        Open(Page.Settings);
        var usual = Model.Settings.DownloadsPath;
        var folder = Path.Combine(_box.Root, "elsewhere");
        Directory.CreateDirectory(folder);
        _dialogs.Directory = folder;
        await Model.Settings.PickFolderCommand.ExecuteAsync(null);
        Assert.Equal(folder, Model.Settings.DownloadsPath);
        Assert.StartsWith(folder, _services.Paths.Work);
        Assert.Equal(folder, AppSettings.Load(_box.Paths.SettingsFile).WorkingDirectory);
        Assert.Empty(Directory.GetFiles(folder));

        // The whole installation works from there and leaves no images behind.
        await InstallAsync(_box.Zip());
        Assert.True(Model.IsSuccess, Model.ResultText);
        Assert.Empty(Directory.GetFiles(folder, "*.img", SearchOption.AllDirectories));

        Model.Settings.ResetFolderCommand.Execute(null);
        Assert.Equal(usual, Model.Settings.DownloadsPath);
        Assert.Null(AppSettings.Load(_box.Paths.SettingsFile).WorkingDirectory);
    }

    [AvaloniaFact]
    public async Task Log_file_can_be_switched_off_and_old_files_deleted()
    {
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood);
        var old = Path.Combine(_box.Paths.Logs, "davincihub-20200101-000000.txt");
        File.WriteAllText(old, "old");
        Open(Page.Settings);
        Assert.StartsWith("Files: 2", Model.Settings.LogsSummary);
        Model.Settings.ClearLogsCommand.Execute(null);
        Assert.False(File.Exists(old));
        Assert.True(File.Exists(_services.Log.FilePath));

        Model.Settings.SaveLogs = false;
        Assert.Null(_services.Log.FilePath);
        Model.Settings.SaveLogs = true;
        _services.Log.Info("after the switch");
        Assert.Contains("after the switch", ReadShared(_services.Log.FilePath!));

        var brief = Model.Log.Lines.Count;
        Model.Settings.DetailedLog = true;
        Assert.True(Model.Log.Lines.Count > brief);
        Assert.True(AppSettings.Load(_box.Paths.SettingsFile).DetailedLog);
    }

    [AvaloniaFact]
    public async Task Update_check_reports_what_github_answers()
    {
        // The page of a private repository answers 404: that is a problem to show, not "up to date".
        _window.Show();
        await UntilAsync(() => Model.Settings.HasUpdateProblem);
        Assert.Contains("404", Model.Settings.UpdateText);

        Restart(FakeHttp.GitHub("999.0.0"));
        _window.Show();
        await UntilAsync(() => Model.Settings.IsUpdateAvailable);
        Assert.Contains("999.0.0", Model.Settings.UpdateText);
        await Model.Settings.OpenUpdateCommand.ExecuteAsync(null);
        Assert.EndsWith("/releases/tag/v999.0.0", _dialogs.Url);

        Restart(FakeHttp.GitHub(AppInfo.Version));
        _window.Show();
        await UntilAsync(() => Model.Settings.IsUpToDate);
    }

    [AvaloniaFact]
    public async Task Language_changes_without_losing_the_archive()
    {
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood);
        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.CanStart && Model.Systems.All(d => d.Lookup is not null));
        Open(Page.Settings);
        Model.Settings.LanguageIndex = 0;
        Assert.Equal(AppLanguage.Russian, Loc.Language);
        Assert.Equal("Диагностика", Model.Navigation[2].Title);
        await UntilAsync(() => Model.IsArchiveValid && !Model.IsVerifying && Model.Systems.All(d => !d.IsLoading));
        await SnapAsync("ru-settings");
        Model.ContinueSessionCommand.Execute(null);
        await UntilAsync(() => Model.CanStart && !Model.IsCheckingDevice);
        AssertChecksShown();
        Assert.Contains(Model.ArchiveChecks, c => c.Title == "Структура ZIP");
        Assert.Contains(Model.DeviceChecks, c => c.Title == "Загрузчик разблокирован");
        await SnapAsync("ru-4-check");
        Model.GoHomeCommand.Execute(null);
        Assert.Contains(Model.Activity.Items, i => i.Title == "Программа запущена");
        await SnapAsync("ru-1-home");
        Open(Page.Systems);
        await SnapAsync("ru-systems");
        Open(Page.Version);
        await SnapAsync("ru-2-version");
        Open(Page.Device);
        await SnapAsync("ru-3-device");
        Open(Page.About);
        await SnapAsync("ru-about");
        Open(Page.Diagnostics);
        await Model.Diagnostics.RunAllCommand.ExecuteAsync(null);
        await SnapAsync("ru-diagnostics");

        Open(Page.Check);
        await UntilAsync(() => Model.CanStart && !Model.IsCheckingDevice);
        Model.OpenConfirmCommand.Execute(null);
        await SnapAsync("ru-5-confirm");
        _phone.Delay = TimeSpan.FromMilliseconds(250);
        Model.IsRiskAccepted = true;
        var installation = Model.ConfirmInstallCommand.ExecuteAsync(null);
        await UntilAsync(() => Model.InstallFraction > 0.6);
        Assert.False(Model.Settings.CanChangeLanguage);
        await SnapAsync("ru-6-install");
        await installation;
        Assert.True(Model.IsSuccess, Model.ResultText);
        await SnapAsync("ru-7-complete");
    }

    // ---- Layout -----------------------------------------------------------------------------------------------------

    [AvaloniaTheory]
    [InlineData("small", 940, 600)]
    [InlineData("medium", 1100, 720)]
    [InlineData("large", 1920, 1080)]
    public async Task Every_page_fits_the_window(string name, double width, double height)
    {
        // Russian texts are longer than English ones.
        Restart(language: "ru");
        _window.Width = width;
        _window.Height = height;
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood && Model.Systems.All(d => d.Lookup is not null));
        foreach (var page in new[] { Page.Home, Page.Systems, Page.Diagnostics, Page.Settings, Page.About, Page.Version })
        {
            Open(page);
            await SnapAsync($"{name}-{page}");
            AssertFits();
        }

        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.CanStart && !Model.IsCheckingDevice);
        foreach (var page in new[] { Page.Device, Page.Check, Page.Confirm })
        {
            Open(page);
            Assert.Equal(page, Model.CurrentPage.Page);
            await SnapAsync($"{name}-{page}");
            AssertFits();
        }

        _phone.Delay = TimeSpan.FromMilliseconds(200);
        Model.IsRiskAccepted = true;
        var installation = Model.ConfirmInstallCommand.ExecuteAsync(null);
        await UntilAsync(() => Model.InstallFraction > 0.4);
        await SnapAsync($"{name}-Install");
        AssertFits();
        await installation;
        await SnapAsync($"{name}-Complete");
        AssertFits();
    }

    /// <summary>
    /// Nothing sticks out to the side, single-line texts are not cut without an ellipsis, the buttons at the bottom are inside the window
    /// and the log keeps a usable height.
    /// </summary>
    private void AssertFits()
    {
        var visible = _window.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible && c.Bounds.Width > 0).ToArray();
        foreach (var control in visible.Where(c => c is Button or TextBlock or Icon || c.Classes.Contains("card")))
        {
            var (left, right) = (control.TranslatePoint(default, _window)!.Value.X, control.TranslatePoint(new Point(control.Bounds.Width, 0), _window)!.Value.X);
            // Cards may be moved by an animation, so a rounding error is allowed.
            var name = $"{Model.CurrentPage.Page}: {control} \"{(control as TextBlock)?.Text}\"";
            Assert.True(left >= -0.5 && right <= _window.ClientSize.Width + 0.5, $"{name} sticks out: {left}…{right}");
            if (control is TextBlock { TextWrapping: TextWrapping.NoWrap } text && text.TextTrimming == TextTrimming.None)
                Assert.True(text.TextLayout.WidthIncludingTrailingWhitespace <= text.Bounds.Width + 1, $"{name} is cut: {text.TextLayout.WidthIncludingTrailingWhitespace} > {text.Bounds.Width}");
            // A control wider than the column it lies in overlaps its neighbour.
            if (control.GetVisualParent() is Control { Bounds.Width: > 0 } parent && control is TextBlock or Button and not ToggleSwitch && parent is Grid or StackPanel or DockPanel)
                Assert.True(control.Bounds.Right <= parent.Bounds.Width + 11, $"{name} leaves its parent: {control.Bounds.Right} > {parent.Bounds.Width}");
        }

        foreach (var button in visible.OfType<Button>().Where(b => b.FindAncestorOfType<Border>() is not null && b.GetVisualAncestors().OfType<Border>().Any(p => p.Classes.Contains("footer"))))
            Assert.True(button.TranslatePoint(new Point(0, button.Bounds.Height), _window)!.Value.Y <= _window.ClientSize.Height, $"{Model.CurrentPage.Page}: a button is below the window");
        Assert.All(visible.OfType<LogPanel>(), l => Assert.True(l.Bounds.Height >= 110, $"Log height: {l.Bounds.Height}"));
    }

    [AvaloniaFact]
    public void Every_icon_exists()
    {
        _window.Show();
        var names = Model.Navigation.Select(n => n.Icon).Concat(Model.Diagnostics.Groups.SelectMany(g => g.Items).Select(i => i.Icon)).Concat(["circle-check", "ban", "circle-x", "check", "x", "minus", "circle", "loader-circle", "triangle-alert"]);
        Assert.All(names, n => Assert.Contains(n, IconData.Paths.Keys));
        Assert.All(_window.GetVisualDescendants().OfType<Icon>().Where(i => i.Kind is not null), i => Assert.Contains(i.Kind!, IconData.Paths.Keys));
    }

    [AvaloniaFact]
    public async Task Log_can_be_expanded_saved_and_copied()
    {
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood);
        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.CanStart);
        var brief = Model.Log.Lines.Count;
        Model.Log.ShowDetails = true;
        Assert.True(Model.Log.Lines.Count > brief);
        Assert.Contains(Model.Log.Lines, l => l.Message.Contains("getvar product"));

        await Model.Log.SaveCommand.ExecuteAsync(null);
        Assert.Contains("SHA-256 rootfs.img", _dialogs.Saved);
        await Model.Log.CopyCommand.ExecuteAsync(null);
        Assert.Contains("SUCCESS", _dialogs.Copied);
        Assert.Contains("SHA-256 rootfs.img", ReadShared(_services.Log.FilePath!));
        await SnapAsync("details");
    }

    /// <summary>Renders the pictures of docs/. It does nothing unless DAVINCIHUB_SCREENSHOTS names a directory.</summary>
    [AvaloniaTheory]
    [InlineData("ru")]
    [InlineData("en")]
    public async Task Pictures_for_the_readme(string language)
    {
        if (Environment.GetEnvironmentVariable("DAVINCIHUB_SCREENSHOTS") is not { Length: > 0 }) return;
        Restart(language: language);
        (_window.Width, _window.Height) = (1280, 1060);
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood && Model.Systems.All(d => d.Lookup is not null));
        await SnapAsync($"docs-home-{language}");
        Model.Settings.ThemeIndex = 1;
        await SnapAsync($"docs-home-light-{language}");
        Model.Settings.ThemeIndex = 0;

        _window.Height = 820;
        Model.Systems[1].InstallCommand.Execute(null);
        await SnapAsync($"docs-version-{language}");
        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.CanStart && !Model.IsCheckingDevice);
        await SnapAsync($"docs-check-{language}");
        Open(Page.Diagnostics);
        await Model.Diagnostics.RunAllCommand.ExecuteAsync(null);
        await SnapAsync($"docs-diagnostics-{language}");
        Open(Page.Check);
        await UntilAsync(() => Model.CanStart && !Model.IsCheckingDevice);
        Model.OpenConfirmCommand.Execute(null);
        await SnapAsync($"docs-confirm-{language}");
        _phone.Delay = TimeSpan.FromMilliseconds(250);
        Model.IsRiskAccepted = true;
        var installation = Model.ConfirmInstallCommand.ExecuteAsync(null);
        await UntilAsync(() => Model.InstallFraction > 0.6);
        await SnapAsync($"docs-install-{language}");
        await installation;
    }

    private async Task InstallAsync(string zip)
    {
        await UntilAsync(() => Model.Connection.IsGood);
        Model.UseZip(zip);
        await UntilAsync(() => Model.CanStart && !Model.IsCheckingDevice);
        Model.OpenConfirmCommand.Execute(null);
        Model.IsRiskAccepted = true;
        await Model.ConfirmInstallCommand.ExecuteAsync(null);
    }

    /// <summary>The page must show exactly what the reports contain, with nothing left in progress.</summary>
    private void AssertChecksShown()
    {
        Assert.Equal(Model.ArchiveReport!.Checks.OrderBy(c => c.Id), Model.ArchiveChecks.Select(c => c.Result).OrderBy(c => c.Id));
        Assert.Equal((Model.DeviceReport?.Checks ?? []).OrderBy(c => c.Id), Model.DeviceChecks.Select(c => c.Result).OrderBy(c => c.Id));
        Assert.DoesNotContain(Model.ArchiveChecks, c => c.IsRunning);
    }

    private static string ReadShared(string path)
    {
        using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        return reader.ReadToEnd();
    }

    private async Task UntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 1500 && !condition(); i++) await Task.Delay(20);
        Assert.True(condition(), "Timed out.\n" + _services.Log.ToText());
    }

    private async Task SnapAsync(string name)
    {
        // Let page transitions finish; the headless platform advances animations only on request.
        for (var i = 0; i < 22; i++)
        {
            await Task.Delay(20);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
        Dispatcher.UIThread.RunJobs();
        using var frame = _window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("DAVINCIHUB_SCREENSHOTS") is not { Length: > 0 } directory) return;
        Directory.CreateDirectory(directory);
        frame.Save(Path.Combine(directory, name + ".png"));
    }

    private sealed class Dialogs : IDialogService
    {
        public string? Zip { get; set; }
        public string? Directory { get; set; }
        public string Saved { get; private set; } = "";
        public string Copied { get; private set; } = "";
        public string Url { get; private set; } = "";

        public Task<string?> PickZipAsync() => Task.FromResult(Zip);
        public Task<string?> PickDirectoryAsync(string title) => Task.FromResult(Directory);

        public Task<string?> SaveTextAsync(string suggestedName, string text)
        {
            Saved = text;
            return Task.FromResult<string?>(suggestedName);
        }

        public Task CopyAsync(string text)
        {
            Copied = text;
            return Task.CompletedTask;
        }

        public Task OpenFileAsync(string path) => Task.CompletedTask;
        public Task OpenDirectoryAsync(string path) => Task.CompletedTask;

        public Task OpenUrlAsync(Uri url)
        {
            Url = url.ToString();
            return Task.CompletedTask;
        }
    }
}
