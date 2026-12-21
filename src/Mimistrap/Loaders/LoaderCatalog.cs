using System.Windows;
using System.Windows.Controls;

namespace Mimistrap.Loaders;

public static partial class LoaderCatalog
{
    public static IReadOnlyList<LoaderStyle> All { get; } = new LoaderStyle[]
    {
        new("classic-light", "Classic white", "2017 to 2021", o => new PlaceholderLoader(o)),
    };
}

/// <summary>Stand-in until the real styles are merged.</summary>
internal class PlaceholderLoader : LoaderWindow
{
    private readonly TextBlock _status = new() { Margin = new Thickness(20) };
    private readonly ProgressBar _bar = new() { Height = 20, Margin = new Thickness(20, 0, 20, 20), Maximum = 1 };
    public PlaceholderLoader(LoaderOptions o) : base(o)
    {
        Width = 420; Height = 150;
        Content = new StackPanel { Children = { _status, _bar } };
    }
    public override void SetStatus(string text) => _status.Text = text;
    public override void SetProgress(double? value) { _bar.IsIndeterminate = value is null; _bar.Value = value ?? 0; }
}
