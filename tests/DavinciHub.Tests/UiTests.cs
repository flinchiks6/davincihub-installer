using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DavinciHub.App.Services;
using DavinciHub.App.ViewModels;
using DavinciHub.App.Views;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Logging;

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
    }

    [AvaloniaFact]
    public async Task Whole_installation_from_the_home_screen_to_the_result()
    {
        _window.Show();
        await UntilAsync(() => Model.Connection.IsGood && Model.Distros.All(d => d.Lookup is not null));
        Assert.Equal(Page.Home, Model.CurrentPage.Page);
        Assert.Equal("0.1.0", Model.Distros[0].Version);
        await SnapAsync("1-home");

        Model.ContinueCommand.Execute(null);
        Assert.Equal(Page.Distro, Model.CurrentPage.Page);
        await SnapAsync("2-distro");

        _dialogs.Zip = _box.Zip();
        await Model.PickZipCommand.ExecuteAsync(null);
        await UntilAsync(() => Model.IsDeviceReady && !Model.IsCheckingDevice);
        Assert.Equal(Page.Verify, Model.CurrentPage.Page);
        Assert.True(Model.IsArchiveValid);
        AssertChecksShown();
        await SnapAsync("3-verify");

        Model.OpenInstallCommand.Execute(null);
        Assert.Equal(Page.Install, Model.CurrentPage.Page);
        Assert.Equal(6, Model.Stages.Count);

        // Pressing "start" only asks; without the check box nothing can begin.
        Model.RequestInstallCommand.Execute(null);
        Assert.True(Model.IsConfirming);
        Assert.False(Model.ConfirmInstallCommand.CanExecute(null));
        Assert.Empty(_phone.Writes);
        await SnapAsync("4-confirm");

        _phone.Delay = TimeSpan.FromMilliseconds(250);
        Model.IsRiskAccepted = true;
        var installation = Model.ConfirmInstallCommand.ExecuteAsync(null);
        await UntilAsync(() => Model.InstallFraction > 0.6);
        Assert.True(Model.IsInstalling);
        Assert.False(Model.CancelInstallCommand.CanExecute(null));
        Assert.False(Model.PickZipCommand.CanExecute(null));
        _window.Close();
        Assert.True(_window.IsVisible, "The window must stay open while a partition is being written.");
        await SnapAsync("5-install");
        await installation;

        Assert.True(Model.IsSuccess, Model.ResultText);
        Assert.Equal(Page.Complete, Model.CurrentPage.Page);
        Assert.Equal(["erase dtbo", "flash boot uboot.img", "flash cache esp.img", "flash userdata rootfs.img"], _phone.Writes);
        Assert.False(Model.CanStart);
        await SnapAsync("6-complete");

        Assert.True(Model.RebootPhoneCommand.CanExecute(null));
        await Model.RebootPhoneCommand.ExecuteAsync(null);
        Assert.Equal("reboot", _phone.Writes[^1]);
        Assert.False(Model.RebootPhoneCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public async Task Fastboot_error_is_shown_as_a_failure()
    {
        _phone.Answers["flash userdata"] = (1, ["Sending sparse 'userdata' 1/3 (786428 KB)          FAILED (Write to device failed (No such device))", "fastboot: error: Command failed"]);
        _window.Show();
        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.CanStart);
        Model.OpenInstallCommand.Execute(null);
        Model.RequestInstallCommand.Execute(null);
        Model.IsRiskAccepted = true;
        await Model.ConfirmInstallCommand.ExecuteAsync(null);

        Assert.True(Model.IsFailure);
        Assert.False(Model.IsSuccess);
        Assert.False(Model.RebootPhoneCommand.CanExecute(null));
        Assert.Contains(_services.Log.Snapshot(), e => e.Level == LogLevel.Error && e.Message.Contains("No such device"));
        await SnapAsync("7-failure");
    }

    [AvaloniaFact]
    public async Task Damaged_archive_blocks_the_installation()
    {
        _window.Show();
        Model.UseZip(_box.Zip(f => f.WrongSums["rootfs.img"] = new string('0', 64)));
        await UntilAsync(() => Model.IsArchiveInvalid);
        Assert.False(Model.OpenInstallCommand.CanExecute(null));
        Assert.False(Model.Navigation[3].IsEnabled);
        Assert.Null(Model.DeviceReport);
        AssertChecksShown();
        Assert.Equal("SHA-256 rootfs.img", Model.ArchiveChecks[0].Title);
        Assert.True(Model.ArchiveChecks[0].IsFailed);
        await SnapAsync("8-damaged");
    }

    [AvaloniaFact]
    public async Task Wrong_phone_blocks_the_installation()
    {
        _phone.Product = "raphael";
        _window.Show();
        await UntilAsync(() => Model.Connection.IsAttention);
        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.DeviceReport is not null);
        Assert.False(Model.CanStart);
        Assert.False(Model.OpenInstallCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public async Task Arch_is_installed_from_its_archive()
    {
        _window.Show();
        await UntilAsync(() => Model.Distros.All(d => d.Lookup is not null));
        Assert.Equal("0.1.0", Model.Distros[1].Version);
        Assert.False(Model.Distros[1].IsLocked);

        // The name of the archive selects the distribution.
        Model.UseZip(_box.Zip(name: "Arch-Davinci-9.9.9.zip"));
        await UntilAsync(() => Model.CanStart && !Model.IsCheckingDevice);
        Assert.Equal("arch-davinci-kde", Model.SelectedDistro!.Profile.Id);
        Assert.Equal("Passed", Model.ArchiveChecks.Single(c => c.Result.Id == "compatibility").Result.Status.ToString());
        await SnapAsync("9-arch-verify");
        Model.NavigateCommand.Execute(Model.Navigation[1]);
        await SnapAsync("9-arch-distro");

        Model.OpenInstallCommand.Execute(null);
        Model.RequestInstallCommand.Execute(null);
        Assert.Empty(_phone.Writes);
        await SnapAsync("9-arch-confirm");
        Model.IsRiskAccepted = true;
        await Model.ConfirmInstallCommand.ExecuteAsync(null);
        Assert.True(Model.IsSuccess, Model.ResultText);
        Assert.Equal(["erase dtbo", "flash boot uboot.img", "flash cache esp.img", "flash userdata rootfs.img"], _phone.Writes);
        await SnapAsync("9-arch-complete");
    }

    [AvaloniaFact]
    public async Task Archive_of_another_distribution_gives_a_warning()
    {
        _window.Show();
        Model.SelectCommand.Execute(Model.Distros[1]);
        Model.UseZip(_box.Zip(name: "renamed.zip"));
        await UntilAsync(() => Model.ArchiveReport is not null);
        Assert.Equal("arch-davinci-kde", Model.SelectedDistro!.Profile.Id);
        Assert.True(Model.ArchiveChecks.Single(c => c.Result.Id == "compatibility").IsWarning);
    }

    [AvaloniaFact]
    public async Task Locked_distribution_is_verified_but_cannot_be_flashed()
    {
        _window.Close();
        _services.Dispose();
        _services = _box.Services(_phone, FakeHttp.GitHub(), _box.LockedCatalog());
        _window = new MainWindow(_services, _dialogs);
        _window.Show();
        Model.UseZip(_box.Zip(name: "Arch-Davinci-9.9.9.zip"));
        await UntilAsync(() => Model.DeviceReport is not null && !Model.IsCheckingDevice);
        Assert.True(Model.IsArchiveValid);
        Assert.True(Model.IsLocked);
        Assert.False(Model.CanStart);
        Assert.False(Model.OpenInstallCommand.CanExecute(null));
        Assert.Null(Model.Plan);
        Assert.Empty(_phone.Writes);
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
    public async Task Language_changes_without_losing_the_archive()
    {
        _window.Show();
        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.CanStart && Model.Distros.All(d => d.Lookup is not null));
        Model.ToggleLanguageCommand.Execute(null);
        Assert.Equal(AppLanguage.Russian, Loc.Language);
        Assert.Equal("Проверка", Model.Navigation[2].Title);
        await UntilAsync(() => Model.CanStart && !Model.IsCheckingDevice && Model.Distros.All(d => !d.IsLoading));
        AssertChecksShown();
        Assert.Contains(Model.ArchiveChecks, c => c.Title == "Структура ZIP");
        Assert.Contains(Model.DeviceChecks, c => c.Title == "Загрузчик разблокирован");
        await SnapAsync("10-russian-verify");
        Model.GoHomeCommand.Execute(null);
        await SnapAsync("11-russian-home");

        Model.OpenInstallCommand.Execute(null);
        Model.RequestInstallCommand.Execute(null);
        await SnapAsync("13-russian-confirm");
        _phone.Delay = TimeSpan.FromMilliseconds(250);
        Model.IsRiskAccepted = true;
        var installation = Model.ConfirmInstallCommand.ExecuteAsync(null);
        await UntilAsync(() => Model.InstallFraction > 0.6);
        await SnapAsync("14-russian-install");
        await installation;
        Assert.True(Model.IsSuccess, Model.ResultText);
        await SnapAsync("15-russian-complete");
    }

    [AvaloniaFact]
    public async Task Every_page_fits_a_small_laptop_screen()
    {
        _window.Width = _window.MinWidth;
        _window.Height = _window.MinHeight;
        _window.Show();
        await SnapAsync("16-small-home");
        Model.UseZip(_box.Zip());
        await UntilAsync(() => Model.CanStart);
        await SnapAsync("17-small-verify");
        AssertFits();
        Model.OpenInstallCommand.Execute(null);
        await SnapAsync("18-small-install");
        AssertFits();
        Model.RequestInstallCommand.Execute(null);
        await SnapAsync("19-small-confirm");
        AssertFits();
    }

    /// <summary>The main buttons are entirely inside the window and the log keeps a usable height.</summary>
    private void AssertFits()
    {
        var buttons = _window.GetVisualDescendants().OfType<Button>()
            .Where(b => b.IsEffectivelyVisible && (b.Classes.Contains("primary") || b.Classes.Contains("danger"))).ToArray();
        Assert.NotEmpty(buttons);
        Assert.All(buttons, b => Assert.True(b.TranslatePoint(new Point(0, b.Bounds.Height), _window)!.Value.Y <= _window.ClientSize.Height));
        Assert.All(_window.GetVisualDescendants().OfType<LogPanel>().Where(l => l.IsEffectivelyVisible), l => Assert.True(l.Bounds.Height >= 110, $"Log height: {l.Bounds.Height}"));
    }

    [AvaloniaFact]
    public async Task Log_can_be_expanded_saved_and_copied()
    {
        _window.Show();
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
        await SnapAsync("12-details");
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
        for (var i = 0; i < 15; i++)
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
        public string Saved { get; private set; } = "";
        public string Copied { get; private set; } = "";

        public Task<string?> PickZipAsync() => Task.FromResult(Zip);
        public Task<string?> PickDirectoryAsync(string title) => Task.FromResult<string?>(null);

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
        public Task OpenUrlAsync(Uri url) => Task.CompletedTask;
    }
}
