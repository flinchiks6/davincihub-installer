using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DavinciHub.App.Services;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Logging;

namespace DavinciHub.App.ViewModels;

public sealed class LogLineViewModel(LogEntry entry)
{
    public string Time => entry.TimeText;
    public string Level => entry.LevelText;
    public string Message => entry.Message;
    public bool IsSuccess => entry.Level == LogLevel.Success;
    public bool IsWarning => entry.Level == LogLevel.Warning;
    public bool IsError => entry.Level == LogLevel.Error;
}

/// <summary>The live log. The short view hides details; warnings and errors are always visible.</summary>
public sealed partial class LogViewModel : ObservableObject, IDisposable
{
    private readonly SessionLog _log;
    private readonly IDialogService _dialogs;
    private int _seen;

    [ObservableProperty] private bool _showDetails;
    [ObservableProperty] private bool _autoScroll = true;
    [ObservableProperty] private string _notice = "";

    public LogViewModel(SessionLog log, IDialogService dialogs)
    {
        _log = log;
        _dialogs = dialogs;
        _log.EntryAdded += OnEntryAdded;
        Sync();
    }

    public ObservableCollection<LogLineViewModel> Lines { get; } = [];

    private void OnEntryAdded(LogEntry entry) => Dispatcher.UIThread.Post(Sync);

    /// <summary>Appends everything not shown yet, so posted updates may be merged without losing lines.</summary>
    private void Sync()
    {
        var entries = _log.Snapshot();
        for (; _seen < entries.Count; _seen++)
            if (ShowDetails || !entries[_seen].IsDetail) Lines.Add(new LogLineViewModel(entries[_seen]));
    }

    partial void OnShowDetailsChanged(bool value)
    {
        Lines.Clear();
        _seen = 0;
        Sync();
    }

    [RelayCommand]
    private async Task CopyAsync()
    {
        await _dialogs.CopyAsync(_log.ToText());
        await ShowNoticeAsync(Loc.T("Скопировано", "Copied"));
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        try
        {
            var path = await _dialogs.SaveTextAsync($"davincihub-log-{DateTime.Now:yyyyMMdd-HHmmss}.txt", _log.ToText());
            if (path is not null) await ShowNoticeAsync(Loc.T("Сохранено", "Saved"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log.Error(Loc.T($"Журнал не сохранён: {e.Message}", $"The log was not saved: {e.Message}"));
        }
    }

    private async Task ShowNoticeAsync(string text)
    {
        Notice = text;
        await Task.Delay(TimeSpan.FromSeconds(2));
        if (Notice == text) Notice = "";
    }

    public void Dispose() => _log.EntryAdded -= OnEntryAdded;
}
