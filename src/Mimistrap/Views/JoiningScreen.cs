using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Mimistrap.Core;
using Path = System.Windows.Shapes.Path;

namespace Mimistrap.Views;

/// <summary>
/// Roblox's old joining screens. Places, sizes and colours are measured from screenshots of each year, and scale with the window.
/// Colours and timing are from Roblox's own Core-Scripts (Apache 2.0), LoadingScript.lua of 2017 and 2018.
/// </summary>
public abstract class JoiningScreen : Canvas
{
    protected static readonly FontFamily SourceSans = Family("Source Sans Pro"), Montserrat = Family("Montserrat");
    protected static readonly bool Moves = SystemParameters.ClientAreaAnimation && !Screenshots.Active;

    protected TextBlock Game { get; } = new() { TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Brushes.White };
    protected TextBlock Creator { get; } = new() { TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Brushes.White };

    public static JoiningScreen Create(string style) => style switch { "2017" => new Joining2017(), "2018" => new Joining2018(), _ => new Joining2022() };

    protected JoiningScreen()
    {
        ClipToBounds = true;
        Background = Look.Solid(0x2D2D2D);
        SizeChanged += (_, e) => { if (e.NewSize is { Width: > 0, Height: > 0 } s) Arrange(s.Width, s.Height); };
    }

    /// <summary>Puts everything in its place for a window of this size.</summary>
    protected abstract void Arrange(double w, double h);

    /// <summary>Called again when the pictures have arrived.</summary>
    public virtual void SetGame(string name, string creator, ImageSource? icon, ImageSource? wide) => (Game.Text, Creator.Text) = (name, creator);

    private static FontFamily Family(string name) => new(new Uri("pack://application:,,,/Blimpstrap;component/Assets/Loading/"), "./#" + name);
    protected static ImageSource Texture(string name) => new BitmapImage(new Uri($"pack://application:,,,/Blimpstrap;component/Assets/Loading/{name}.png"));

    protected static Image Picture(Stretch stretch)
    {
        var image = new Image { Stretch = stretch };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        return image;
    }

    protected static void Put(FrameworkElement e, double x, double y, double w, double h)
    {
        (e.Width, e.Height) = (w, h);
        SetLeft(e, x);
        SetTop(e, y);
    }

    /// <summary>One line of text with its middle at <paramref name="y"/>.</summary>
    protected static void Line(TextBlock t, double x, double y, double w, double size)
    {
        t.FontSize = size;
        t.LineHeight = size * 1.4;
        t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        Put(t, x, y - size * 0.7, w, size * 1.4);
    }

    /// <summary>One turn in two seconds, for as long as it is shown.</summary>
    protected static void Turn(FrameworkElement element, double from, IEasingFunction? easing)
    {
        var rotation = new RotateTransform(from);
        element.RenderTransformOrigin = new Point(0.5, 0.5);
        element.RenderTransform = rotation;
        if (!Moves) return;
        element.Loaded += (_, _) => rotation.BeginAnimation(RotateTransform.AngleProperty,
            new DoubleAnimation(from, from + 360, TimeSpan.FromSeconds(2)) { RepeatBehavior = RepeatBehavior.Forever, EasingFunction = easing });
        element.Unloaded += (_, _) => rotation.BeginAnimation(RotateTransform.AngleProperty, null);
    }
}

/// <summary>2015 to 2017: the dark pattern, the name in the corner and the blue ring.</summary>
internal sealed class Joining2017 : JoiningScreen
{
    private readonly ImageBrush _pattern = new(Texture("darkLoadingTexture")) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute };
    private readonly Image _ring = Picture(Stretch.Uniform);
    private readonly TextBlock _loading = new() { Text = "Loading...", FontFamily = SourceSans, Foreground = Brushes.White, TextAlignment = TextAlignment.Center };

    public Joining2017()
    {
        Background = _pattern;
        Game.FontFamily = Creator.FontFamily = SourceSans;
        _ring.Source = Texture("loadingCircle");
        Turn(_ring, 0, null);
        foreach (var e in new UIElement[] { Game, Creator, _ring, _loading }) Children.Add(e);
    }

    protected override void Arrange(double w, double h)
    {
        double s = h / 628;
        _pattern.Viewport = new Rect(0, 0, 377 * s, 377 * s);
        Line(Game, 76 * s, h - 71 * s, Math.Max(1, w - 300 * s), 30 * s);
        Line(Creator, 76 * s, h - 41.5 * s, Math.Max(1, w - 300 * s), 18.5 * s);
        Put(_ring, w - 169 * s, h - 124 * s, 90 * s, 90 * s);
        Line(_loading, w - 169 * s, h - 78 * s, 90 * s, 12 * s);
    }

    public override void SetGame(string name, string creator, ImageSource? icon, ImageSource? wide) => base.SetGame(name, creator.Length > 0 ? "By " + creator : "", icon, wide);
}

/// <summary>2018 to 2020: the game's picture in the middle, and the white logo that turns in the corner.</summary>
internal sealed class Joining2018 : JoiningScreen
{
    private readonly Image _picture = Picture(Stretch.Uniform);
    private readonly TextBlock _status = new() { Text = "Joining server", Foreground = Brushes.White };
    /// <summary>A square with a square hole.</summary>
    private readonly Path _logo = new() { Fill = Brushes.White, Stretch = Stretch.Uniform, Data = Geometry.Parse("F0 M0,0 H100 V100 H0 Z M39,39 H61 V61 H39 Z") };

    public Joining2018()
    {
        foreach (var t in new[] { Game, Creator, _status }) (t.FontFamily, t.TextAlignment) = (SourceSans, TextAlignment.Center);
        Creator.FontWeight = _status.FontWeight = FontWeights.Light;
        Turn(_logo, 8, new CubicEase { EasingMode = EasingMode.EaseInOut });
        foreach (var e in new UIElement[] { _picture, Game, Creator, _status, _logo }) Children.Add(e);
    }

    protected override void Arrange(double w, double h)
    {
        double s = h / 884;
        Put(_picture, (w - 369 * s) / 2, 250 * s, 369 * s, 207 * s);
        Line(Game, 40 * s, 492.5 * s, Math.Max(1, w - 80 * s), 60 * s);
        Line(Creator, 40 * s, 544 * s, Math.Max(1, w - 80 * s), 24 * s);
        Line(_status, 40 * s, 574 * s, Math.Max(1, w - 80 * s), 20 * s);
        Put(_logo, w - 118 * s, h - 107 * s, 67 * s, 67 * s);
    }

    public override void SetGame(string name, string creator, ImageSource? icon, ImageSource? wide)
    {
        base.SetGame(name, creator.Length > 0 ? "By " + creator : "", icon, wide);
        _picture.Source = wide ?? icon;
    }
}

/// <summary>2021 to 2025: the game's icon on a dark panel, in front of its blurred picture that slowly moves.</summary>
internal sealed class Joining2022 : JoiningScreen
{
    private readonly Image _icon = Picture(Stretch.UniformToFill), _back = Picture(Stretch.UniformToFill);
    private readonly Border _panel = new() { Background = new SolidColorBrush(Color.FromArgb(217, 0x11, 0x12, 0x14)) };
    private readonly TranslateTransform _drift = new();

    public Joining2022()
    {
        Background = Look.Solid(0x191B1D);
        _back.Opacity = 0;
        _back.RenderTransform = _drift;
        _back.Effect = new BlurEffect { Radius = 14, RenderingBias = RenderingBias.Performance };
        Game.FontFamily = Creator.FontFamily = Montserrat;
        Game.FontWeight = FontWeights.Bold;
        Creator.FontWeight = FontWeights.Medium;
        Creator.Foreground = Look.Solid(0xBDBEBE);
        Game.TextAlignment = Creator.TextAlignment = TextAlignment.Center;
        foreach (var e in new UIElement[] { _back, _panel, _icon, Game, Creator }) Children.Add(e);
        Unloaded += (_, _) => _drift.BeginAnimation(TranslateTransform.XProperty, null);
    }

    protected override void Arrange(double w, double h)
    {
        double s = Math.Min(w / 1503, h / 760), icon = 177 * s, top = h * 0.42 - 57 * s, middle = w / 2;
        double wide = Math.Max(w * 1.25, h * 1.1 * 16 / 9);
        Put(_back, (w - wide) / 2, (h - wide * 9 / 16) / 2, wide, wide * 9 / 16);
        Put(_panel, w * 0.1515, top, w * 0.697, 202 * s);
        _panel.CornerRadius = new CornerRadius(4 * s);
        Put(_icon, middle - icon / 2, top - icon / 2, icon, icon);
        _icon.Clip = new RectangleGeometry(new Rect(0, 0, icon, icon), 4 * s, 4 * s);
        Line(Game, w * 0.17, top + 127 * s, w * 0.66, 23 * s);
        Line(Creator, w * 0.17, top + 171 * s, w * 0.66, 14.5 * s);
        if (Moves)
            _drift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation((wide - w) / 2 - 20 * s, -(wide - w) / 2 + 20 * s, TimeSpan.FromSeconds(20))
                { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
    }

    public override void SetGame(string name, string creator, ImageSource? icon, ImageSource? wide)
    {
        base.SetGame(name, creator, icon, wide);
        if (icon is not null) _icon.Source = icon;
        if (wide is null || _back.Source is not null) return;
        _back.Source = wide;
        if (Moves) _back.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromSeconds(0.4)));
        else _back.Opacity = 1;
    }
}
