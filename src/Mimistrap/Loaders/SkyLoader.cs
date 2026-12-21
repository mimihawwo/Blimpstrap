using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Mimistrap.Views;

namespace Mimistrap.Loaders;

/// <summary>Blimpstrap's own launch window: the blimp crosses the sky while Roblox downloads, with the chosen icon on its side.</summary>
internal sealed class SkyLoader : StyledLoader
{
    private const double Reach = 170; // how far the blimp gets from the middle
    private readonly TranslateTransform _place = new();
    private double? _shown;

    public SkyLoader(LoaderOptions options) : base(options, 640, 360, Brushes.Transparent, radius: 14)
    {
        Foreground = BuildColor = Brushes.White;
        BuildTop = 12;
        var sky = new Sky(640, 360, options.SkyColors, 210, always: true, ad: options.Icon) { Clip = new RectangleGeometry(new Rect(0, 0, 640, 360), 14, 14) };
        sky.Blimp.Margin = new Thickness(0, 0, 0, 70);
        sky.Blimp.RenderTransform = _place;
        Place(sky, 0, 0, 640, 360);
        Status.FontSize = 16;
        Status.FontWeight = FontWeights.SemiBold;
        Status.TextAlignment = TextAlignment.Center;
        Place(Status, 40, 258, 560, 26);
        Track(60, 292, 520, 8, new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), Brushes.White, radius: 4);
        Place(Cancel(new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), Brushes.White, 13), 270, 315, 100, 28);
    }

    public override void SetProgress(double? value)
    {
        base.SetProgress(value);
        if (value == _shown) return;
        _shown = value;
        var to = value is { } v ? (Math.Clamp(v, 0, 1) * 2 - 1) * Reach : 0;
        if (Look.Moves && IsVisible) _place.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(700)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        else _place.X = to;
    }
}
