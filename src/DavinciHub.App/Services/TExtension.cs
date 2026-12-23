using DavinciHub.Core.Infrastructure;

namespace DavinciHub.App.Services;

/// <summary>XAML: <c>Text="{l:T Ru='…', En='…'}"</c>. Evaluated when the view is loaded; changing the language reloads the view.</summary>
public sealed class TExtension
{
    public string Ru { get; set; } = "";
    public string En { get; set; } = "";

    public string ProvideValue() => Loc.T(Ru, En);
}
