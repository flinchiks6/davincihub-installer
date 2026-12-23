using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using DavinciHub.Core.Archives;

namespace DavinciHub.App.ViewModels;

public sealed partial class CheckItemViewModel(CheckResult result) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(Detail), nameof(HasDetail), nameof(Icon), nameof(IsPassed), nameof(IsWarning), nameof(IsFailed), nameof(IsRunning))]
    private CheckResult _result = result;

    public string Title => Result.Title;
    public string Detail => Result.Detail;
    public bool HasDetail => Result.Detail.Length > 0;
    public bool IsPassed => Result.Status == CheckStatus.Passed;
    public bool IsWarning => Result.Status == CheckStatus.Warning;
    public bool IsFailed => Result.Status == CheckStatus.Failed;
    public bool IsRunning => Result.Status == CheckStatus.Running;

    public string Icon => Result.Status switch
    {
        CheckStatus.Passed => "check",
        CheckStatus.Warning => "triangle-alert",
        CheckStatus.Failed => "x",
        CheckStatus.Running => "loader-circle",
        CheckStatus.Skipped => "minus",
        _ => "circle"
    };

    public static void Apply(ObservableCollection<CheckItemViewModel> items, CheckResult result)
    {
        var existing = items.FirstOrDefault(i => i.Result.Id == result.Id);
        if (existing is null) items.Add(new CheckItemViewModel(result));
        else existing.Result = result;
    }
}
