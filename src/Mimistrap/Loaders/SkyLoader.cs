using System.Windows;
using System.Windows.Media;
using Mimistrap.Views;

namespace Mimistrap.Loaders;

/// <summary>Blimpstrap's own launch window: the blimp flies above the bar, with the chosen icon on its side.</summary>
internal sealed class SkyLoader : StyledLoader
{
    private readonly SkyPilot _pilot;

    public SkyLoader(LoaderOptions options) : base(options, 640, 360, Brushes.Transparent, radius: 14)
    {
        Foreground = BuildColor = Brushes.White;
        BuildTop = 12;
        var sky = new Sky(640, 360, options.SkyColors, 210, always: true, ad: options.Icon) { Clip = new RectangleGeometry(new Rect(0, 0, 640, 360), 14, 14) };
        sky.Blimp.Margin = new Thickness(0, 0, 0, 70);
        sky.Shade(0.3, 0.7);
        if (options.ShowBuild) sky.Shade(0.24, 0.08);
        Place(sky, 0, 0, 640, 360);
        Status.FontSize = 16;
        Status.FontWeight = FontWeights.SemiBold;
        Status.TextAlignment = TextAlignment.Center;
        Place(Status, 40, 258, 560, 26);
        Track(60, 292, 520, 8, new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), Brushes.White, radius: 4);
        Place(Cancel(new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), Brushes.White, 13), 270, 315, 100, 28);
        _pilot = new SkyPilot(sky, Rail, 520);
    }

    public override void SetProgress(double? value) => _pilot.SetProgress(value);
}

/// <summary>Lets a <see cref="SkyFlight"/> move both the blimp of a sky and the bar in the middle below it.</summary>
internal sealed class SkyPilot
{
    private readonly SkyFlight _flight = new();
    private readonly Sky _sky;
    private readonly LoaderRail _rail;
    private readonly double _width;

    public SkyPilot(Sky sky, LoaderRail rail, double width)
    {
        (_sky, _rail, _width) = (sky, rail, width);
        sky.Frame += dt => { _flight.Step(dt); Show(); };
        Show();
    }

    public void SetProgress(double? value)
    {
        _flight.Progress = value;
        if (_sky.Running) return;
        _flight.Settle();
        Show();
    }

    private void Show()
    {
        _rail.Drive(_flight.Left, _flight.Right);
        (_sky.Away, _sky.Facing, _sky.Power, _sky.Wind) = ((_flight.Place - 0.5) * _width, _flight.Facing, _flight.Power, _flight.Wind);
        _sky.Pose();
    }
}
