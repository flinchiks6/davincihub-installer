using Avalonia;
using Avalonia.Controls;
using DavinciHub.App.ViewModels;

namespace DavinciHub.App.Components;

public sealed partial class StageListView : UserControl
{
    public static readonly StyledProperty<IEnumerable<StageViewModel>?> ItemsProperty =
        AvaloniaProperty.Register<StageListView, IEnumerable<StageViewModel>?>(nameof(Items));

    public StageListView() => InitializeComponent();

    public IEnumerable<StageViewModel>? Items { get => GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
}
