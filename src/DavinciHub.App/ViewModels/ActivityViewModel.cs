using System.Collections.ObjectModel;
using System.Globalization;
using DavinciHub.Core.Logging;

namespace DavinciHub.App.ViewModels;

/// <param name="title">Evaluated on access, so that the list follows the language of the interface.</param>
public sealed class ActivityItemViewModel(LogLevel level, Func<string> title, Func<string>? detail)
{
    public string Time { get; } = DateTimeOffset.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    public string Title => title();
    public string Detail => detail?.Invoke() ?? "";
    public bool HasDetail => Detail.Length > 0;
    public bool IsSuccess => level == LogLevel.Success;
    public bool IsWarning => level == LogLevel.Warning;
    public bool IsError => level == LogLevel.Error;
}

/// <summary>The main events of this session, newest first. Everything else is in the full log.</summary>
public sealed class ActivityViewModel
{
    private const int Limit = 60;

    public ObservableCollection<ActivityItemViewModel> Items { get; } = [];

    public void Add(LogLevel level, Func<string> title, Func<string>? detail = null)
    {
        Items.Insert(0, new ActivityItemViewModel(level, title, detail));
        if (Items.Count > Limit) Items.RemoveAt(Items.Count - 1);
    }
}
