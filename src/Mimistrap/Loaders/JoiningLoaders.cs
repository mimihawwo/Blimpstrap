using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Path = System.Windows.Shapes.Path;

namespace Mimistrap.Loaders;

/// <summary>
/// Roblox's old joining screens as launch windows. Sizes, colours and timing are from Roblox's own Core-Scripts (Apache 2.0),
/// CoreScriptsRoot/LoadingScript.lua of 2017 and 2018, and from its loading screen of 2023, the last one before the anti-cheat.
/// They show the game when one is being joined, and otherwise the title and icon from the settings.
/// </summary>
internal abstract class JoiningLoader : StyledLoader
{
    protected const int W = 854, H = 480;
    protected static readonly FontFamily SourceSans = Family("Source Sans Pro"), Montserrat = Family("Montserrat");
    protected static readonly SolidColorBrush Dark = ColorBrush(0x2D2D2D);

    protected TextBlock Game { get; } = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    protected TextBlock Creator { get; } = new() { TextTrimming = TextTrimming.CharacterEllipsis };

    protected JoiningLoader(LoaderOptions options, Brush background, bool closeOnTheLeft = false) : base(options, W, H, background)
    {
        Foreground = BuildColor = Status.Foreground = Brushes.White;
        BuildTop = 46;
        Game.Text = options.Title;
        Loaded += (_, _) => Finish(closeOnTheLeft);
    }

    private static FontFamily Family(string name) => new(new Uri("pack://application:,,,/Blimpstrap;component/Assets/Loading/"), "./#" + name);
    protected static ImageSource Texture(string name) => new BitmapImage(new Uri($"pack://application:,,,/Blimpstrap;component/Assets/Loading/{name}.png"));

    /// <summary>On top of everything else: the close button, and a thin bar while something downloads. The originals had no bar.</summary>
    private void Finish(bool left)
    {
        if (Rail.Parent is not null) return;
        Track(0, H - 4, W, 4, new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), Brushes.White);
        var close = Cancel(Brushes.Transparent, Brushes.White, 15);
        close.Content = "\u2715";
        close.ToolTip = "Cancel";
        System.Windows.Automation.AutomationProperties.SetName(close, "Cancel");
        Place(close, left ? 8 : W - 40, 8, 32, 32);
    }

    public override FrameworkElement TakeDrawing()
    {
        Finish(this is Joining2022Loader);
        return base.TakeDrawing();
    }

    public override void SetProgress(double? value)
    {
        Rail.Visibility = value is null ? Visibility.Hidden : Visibility.Visible;
        base.SetProgress(value);
    }

    public override bool ShowsGame => true;

    public override void SetGame(string name, string creator, ImageSource? icon, ImageSource? picture) =>
        (Game.Text, Creator.Text) = (name, creator);

    /// <summary>One turn in two seconds, for as long as the window is open.</summary>
    protected void Turn(FrameworkElement element, double from, IEasingFunction? easing)
    {
        var rotation = new RotateTransform(from);
        element.RenderTransformOrigin = new Point(0.5, 0.5);
        element.RenderTransform = rotation;
        if (!SystemParameters.ClientAreaAnimation) return;
        rotation.BeginAnimation(RotateTransform.AngleProperty,
            new DoubleAnimation(from, from + 360, TimeSpan.FromSeconds(2)) { RepeatBehavior = RepeatBehavior.Forever, EasingFunction = easing });
        Closed += (_, _) => rotation.BeginAnimation(RotateTransform.AngleProperty, null);
    }
}

/// <summary>2015 to 2017: the dark pattern, the name in the corner and the blue ring.</summary>
internal sealed class Joining2017Loader : JoiningLoader
{
    public Joining2017Loader(LoaderOptions options) : base(options, Dark)
    {
        Place(new System.Windows.Shapes.Rectangle
        {
            Fill = new ImageBrush(Texture("darkLoadingTexture")) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 400, 400) },
        }, 0, 0, W, H);
        Game.FontFamily = Creator.FontFamily = Status.FontFamily = SourceSans;
        Game.FontSize = 24;
        Creator.FontSize = Status.FontSize = 15;
        Place(Game, 60, 390, 560, 32);
        Place(Creator, 60, 422, 560, 22);
        Status.Opacity = 0.75;
        Place(Status, 60, 444, 560, 22);
        var ring = new Image { Source = Texture("loadingCircle") };
        RenderOptions.SetBitmapScalingMode(ring, BitmapScalingMode.HighQuality);
        Place(ring, 712, 370, 88, 88);
        Turn(ring, 0, null);
        Place(new TextBlock { Text = "Loading...", FontFamily = SourceSans, FontSize = 14, TextAlignment = TextAlignment.Center }, 712, 404, 88, 22);
    }

    public override void SetGame(string name, string creator, ImageSource? icon, ImageSource? picture) => base.SetGame(name, "By " + creator, icon, picture);
}

/// <summary>2018 to 2020: the game's picture in the middle and the white logo that turns in the corner.</summary>
internal sealed class Joining2018Loader : JoiningLoader
{
    private readonly Image _picture;

    public Joining2018Loader(LoaderOptions options) : base(options, Dark)
    {
        _picture = AppIcon();
        Place(_picture, 291, 92, 272, 153);
        Game.FontFamily = SourceSans;
        Creator.FontFamily = Status.FontFamily = SourceSans;
        Creator.FontWeight = Status.FontWeight = FontWeights.Light;
        Game.FontSize = 36;
        Creator.FontSize = 18;
        Status.FontSize = 16;
        foreach (var t in new[] { Game, Creator, Status }) t.TextAlignment = TextAlignment.Center;
        Place(Game, 60, 253, W - 120, 48);
        Place(Creator, 60, 303, W - 120, 26);
        Place(Status, 60, 331, W - 120, 24);
        // a square with a square hole, already leaning by 15 degrees as in the original picture
        var logo = new Grid { Children = { new Path { Fill = Brushes.White, Stretch = Stretch.Uniform, Data = Geometry.Parse("F0 M0,0 H100 V100 H0 Z M37,37 H63 V63 H37 Z"), Margin = new Thickness(6) } } };
        Place(logo, W - 88, H - 86, 52, 52);
        Turn(logo, 15, new CubicEase { EasingMode = EasingMode.EaseInOut });
    }

    public override void SetGame(string name, string creator, ImageSource? icon, ImageSource? picture)
    {
        base.SetGame(name, "By " + creator, icon, picture);
        if ((picture ?? icon) is { } p) _picture.Source = p;
    }
}

/// <summary>2021 to 2025: the game's icon on a dark panel, in front of its picture that slowly moves.</summary>
internal sealed class Joining2022Loader : JoiningLoader
{
    private readonly Image _icon;
    private readonly Image _back = new() { Stretch = Stretch.UniformToFill, Opacity = 0 };

    public Joining2022Loader(LoaderOptions options) : base(options, ColorBrush(0x191B1D), closeOnTheLeft: true)
    {
        // one and a half times as wide as the window, so there is room to move
        var behind = new Canvas { ClipToBounds = true };
        _back.Width = W * 1.5;
        _back.Height = W * 1.5 * 432 / 768;
        Canvas.SetTop(_back, (H - _back.Height) / 2);
        Canvas.SetLeft(_back, -W * 0.25);
        behind.Children.Add(_back);
        Place(behind, 0, 0, W, H);
        Place(new Border { Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(128, 0, 0, 0), new Point(0, 0.5), new Point(0, 1)) }, 0, 0, W, H);

        const int width = W * 6 / 10, x = (W - width) / 2, top = 168, icon = 100;
        Place(new Border { Background = new SolidColorBrush(Color.FromArgb(204, 0x11, 0x12, 0x14)), CornerRadius = new CornerRadius(8) }, x, top, width, 164);
        _icon = AppIcon();
        _icon.Clip = new RectangleGeometry(new Rect(0, 0, icon, icon), 8, 8);
        Place(_icon, (W - icon) / 2, top - icon / 2, icon, icon);
        Game.FontFamily = Creator.FontFamily = Status.FontFamily = Montserrat;
        Game.FontWeight = FontWeights.Bold;
        Creator.FontWeight = Status.FontWeight = FontWeights.Medium;
        Game.FontSize = 20;
        Creator.FontSize = Status.FontSize = 12;
        Creator.Foreground = Status.Foreground = ColorBrush(0xBDBEBE);
        foreach (var t in new[] { Game, Creator, Status }) t.TextAlignment = TextAlignment.Center;
        Place(Game, x + 20, top + 74, width - 40, 28);
        Place(Creator, x + 20, top + 118, width - 40, 20);
        Place(Status, 60, H - 40, W - 120, 20);
    }

    public override void SetGame(string name, string creator, ImageSource? icon, ImageSource? picture)
    {
        base.SetGame(name, creator, icon, picture);
        if (icon is not null) _icon.Source = icon;
        if (picture is null) return;
        _back.Source = picture;
        if (!SystemParameters.ClientAreaAnimation) { _back.Opacity = 1; return; }
        _back.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromSeconds(0.6)));
        _back.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(0, -W * 0.5, TimeSpan.FromSeconds(20)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
        Closed += (_, _) => _back.BeginAnimation(Canvas.LeftProperty, null);
    }
}
