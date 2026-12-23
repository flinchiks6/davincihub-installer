using CommunityToolkit.Mvvm.ComponentModel;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Install;

namespace DavinciHub.App.ViewModels;

public sealed partial class StageViewModel(StageUpdate update, string? description) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Icon), nameof(Duration), nameof(IsSucceeded), nameof(IsFailed), nameof(IsRunning), nameof(IsIdle))]
    private StageUpdate _update = update;

    public string Title => Update.Title;
    public string? Description => description;
    public bool HasDescription => !string.IsNullOrEmpty(description);
    public string Duration => Update.Duration is { } time ? Format.Duration(time) : Update.Status == StageStatus.Skipped ? Loc.T("не выполнялось", "not run") : "";
    public bool IsSucceeded => Update.Status == StageStatus.Succeeded;
    public bool IsFailed => Update.Status == StageStatus.Failed;
    public bool IsRunning => Update.Status == StageStatus.Running;
    public bool IsIdle => Update.Status is StageStatus.Pending or StageStatus.Skipped;

    public string Icon => Update.Status switch
    {
        StageStatus.Succeeded => "check",
        StageStatus.Failed => "x",
        StageStatus.Running => "loader-circle",
        StageStatus.Skipped => "minus",
        _ => "circle"
    };
}
