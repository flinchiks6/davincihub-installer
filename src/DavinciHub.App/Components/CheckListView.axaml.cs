using Avalonia;
using Avalonia.Controls;
using DavinciHub.App.ViewModels;

namespace DavinciHub.App.Components;

public sealed partial class CheckListView : UserControl
{
    public static readonly StyledProperty<IEnumerable<CheckItemViewModel>?> ItemsProperty =
        AvaloniaProperty.Register<CheckListView, IEnumerable<CheckItemViewModel>?>(nameof(Items));

    public CheckListView() => InitializeComponent();

    public IEnumerable<CheckItemViewModel>? Items { get => GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
}
