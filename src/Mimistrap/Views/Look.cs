using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Mimistrap.Views;

/// <summary>Blimpstrap's own colours and movement, on top of the normal Windows controls.</summary>
public static class Look
{
    /// <summary>Off while Windows has animations turned off, and for the screenshot tool.</summary>
    public static bool Moves => SystemParameters.ClientAreaAnimation && !Screenshots.Active;

    private static bool _listening;
    private static string _theme = "System";

    public static void Apply(string theme)
    {
        _theme = theme;
        if (!_listening)
        {
            _listening = true;
            SystemEvents.UserPreferenceChanged += (_, e) => { if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Accessibility) Application.Current?.Dispatcher.BeginInvoke(Colour); };
        }
        Colour();
    }

    private static void Colour()
    {
        var r = Application.Current.Resources;
        string[] accent = { "AccentFillColorDefaultBrush", "AccentFillColorSecondaryBrush", "AccentFillColorTertiaryBrush", "TextOnAccentFillColorPrimaryBrush", "TextOnAccentFillColorSecondaryBrush",
            "AccentButtonBackground", "AccentButtonBackgroundPointerOver", "AccentButtonBackgroundPressed", "AccentButtonForeground", "AccentButtonForegroundPointerOver", "AccentButtonForegroundPressed" };
        if (SystemParameters.HighContrast) // those colours are chosen for someone's eyes, so they win
        {
            foreach (var key in accent) r.Remove(key);
            r["SkyBrush"] = SystemColors.WindowBrush;
            r["NavSelectedBrush"] = SystemColors.HighlightBrush;
            r["NavSelectedTextBrush"] = SystemColors.HighlightTextBrush;
            r["NavHoverBrush"] = Brushes.Transparent;
            return;
        }
        var dark = _theme == "Dark" || _theme != "Light" && Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;
        foreach (var (key, rgb) in accent.Zip(new[] { 0xD63A86, 0xC43179, 0xAE2A6B, 0xFFFFFF, 0xFFE3F1, 0xD63A86, 0xC43179, 0xAE2A6B, 0xFFFFFF, 0xFFFFFF, 0xFFE3F1 })) r[key] = Solid(rgb);
        r["SkyBrush"] = dark ? Fade(90, 0x120D22, 0x1C1233, 0x2A1538) : Fade(90, 0xFFF8FC, 0xF8F0FB, 0xF1E6F8);
        r["NavSelectedBrush"] = dark ? Fade(0, 0x7A2A5E, 0x46234F) : Fade(0, 0xF6BEDA, 0xF3DDF0);
        r["NavSelectedTextBrush"] = Solid(dark ? 0xFFFFFF : 0x4A1035);
        r["NavHoverBrush"] = new SolidColorBrush(dark ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(28, 160, 40, 110));
    }

    public static SolidColorBrush Solid(int rgb) => new(Rgb(rgb));
    private static Color Rgb(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    public static LinearGradientBrush Fade(double angle, params int[] rgb)
    {
        var stops = new GradientStopCollection(rgb.Select((c, i) => new GradientStop(Rgb(c), i / (double)Math.Max(1, rgb.Length - 1))));
        return new LinearGradientBrush(stops, angle);
    }

    /// <summary>Each part of the app has its own colour, so pages are easy to recognise.</summary>
    public static Brush Tile(string group) => group switch
    {
        "Play" => Fade(45, 0xFF8CC6, 0xC92C86),
        "Look" => Fade(45, 0xC79BFF, 0x7C3FD6),
        "Game" => Fade(45, 0x7CC4FF, 0x2E64D2),
        "Mods" => Fade(45, 0xFFB573, 0xDB4B4B),
        _ => Fade(45, 0x9AA7C7, 0x4F5B80),
    };

    public static FrameworkElement Badge(string glyph, string group, double size) => new Border
    {
        Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.27), Background = Tile(group),
        Child = new TextBlock
        {
            Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = size * 0.5, Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        },
    };

    private static readonly IEasingFunction Out = new CubicEase { EasingMode = EasingMode.EaseOut };

    /// <summary>Fades something in while it slides into place.</summary>
    public static void Enter(UIElement e, double dx, double dy, int delay = 0, int ms = 260)
    {
        if (!Moves) return;
        var move = new TranslateTransform(dx, dy);
        e.RenderTransform = move;
        e.Opacity = 0;
        var begin = TimeSpan.FromMilliseconds(delay);
        var time = TimeSpan.FromMilliseconds(ms);
        var show = new DoubleAnimation(0, 1, time) { BeginTime = begin, EasingFunction = Out };
        // back to normal values at the end, so nothing stays under an animation's control
        show.Completed += (_, _) => { e.BeginAnimation(UIElement.OpacityProperty, null); e.Opacity = 1; if (e.RenderTransform == move) e.RenderTransform = Transform.Identity; };
        e.BeginAnimation(UIElement.OpacityProperty, show);
        move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(dx, 0, time) { BeginTime = begin, EasingFunction = Out });
        move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(dy, 0, time) { BeginTime = begin, EasingFunction = Out });
    }

    /// <summary>A small bounce, for a clicked icon.</summary>
    public static void Pop(FrameworkElement e)
    {
        if (!Moves) return;
        var scale = new ScaleTransform(1, 1);
        e.RenderTransformOrigin = new Point(0.5, 0.5);
        e.RenderTransform = scale;
        var pop = new DoubleAnimation(0.7, 1, TimeSpan.FromMilliseconds(420)) { EasingFunction = new BackEase { Amplitude = 0.9, EasingMode = EasingMode.EaseOut } };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
    }

    /// <summary>The airship from the logo, without its tile. Same shapes as tools/make-logo.ps1.</summary>
    public static FrameworkElement Blimp(double width, Brush body, Brush lines)
    {
        static Geometry Geo(string d) => Geometry.Parse(d);
        var g = new DrawingGroup();
        using (var dc = g.Open())
        {
            var round = new Pen(body, 12) { LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(body, round, Geo("M 128,190 L 92,146 L 146,146 L 196,190 Z"));
            dc.DrawGeometry(body, round, Geo("M 128,276 L 92,320 L 146,320 L 196,276 Z"));
            dc.DrawEllipse(body, null, new Point(262, 233), 172, 82);
            var line = new Pen(lines, 9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawLine(line, new Point(76, 233), new Point(168, 233));
            dc.DrawGeometry(null, line, Geo("M 208,174 Q 238,233 208,292"));
            dc.DrawGeometry(null, line, Geo("M 322,172 Q 352,233 322,294"));
            dc.DrawRoundedRectangle(body, null, new Rect(218, 330, 100, 38), 16, 16);
            var strut = new Pen(body, 11);
            dc.DrawLine(strut, new Point(238, 308), new Point(238, 334));
            dc.DrawLine(strut, new Point(298, 308), new Point(298, 334));
            foreach (var x in new[] { 240, 268, 296 }) dc.DrawEllipse(lines, null, new Point(x, 349), 7, 7);
        }
        return new Image { Source = new DrawingImage(g), Width = width, Stretch = Stretch.Uniform };
    }

    /// <summary>Runs an endless animation only while its window is in front, so nothing is drawn behind a game.</summary>
    public static void WhileActive(FrameworkElement e, Action<bool> run)
    {
        Window? window = null;
        void Update(object? sender, EventArgs args) => run(window is { IsActive: true } && Moves);
        e.Loaded += (_, _) =>
        {
            if (window is not null || Window.GetWindow(e) is not { } w) return;
            window = w;
            w.Activated += Update;
            w.Deactivated += Update;
            Update(null, EventArgs.Empty);
        };
        e.Unloaded += (_, _) =>
        {
            if (window is null) return;
            window.Activated -= Update;
            window.Deactivated -= Update;
            window = null;
            run(false);
        };
    }

    /// <summary>Endless movement is slow, so a low frame rate looks the same and costs far less.</summary>
    public static T Calm<T>(T animation) where T : Timeline { Timeline.SetDesiredFrameRate(animation, 24); return animation; }

    /// <summary>Slow rising and falling, like something that floats.</summary>
    public static void Float(FrameworkElement e, double height, double tilt, double seconds)
    {
        var move = new TranslateTransform();
        var turn = new RotateTransform();
        e.RenderTransformOrigin = new Point(0.5, 0.5);
        e.RenderTransform = new TransformGroup { Children = { turn, move } };
        e.CacheMode = new BitmapCache(2);
        WhileActive(e, on =>
        {
            DoubleAnimation? Swing(double by, double s) => on
                ? Calm(new DoubleAnimation(-by, by, TimeSpan.FromSeconds(s)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }) : null;
            move.BeginAnimation(TranslateTransform.YProperty, Swing(height, seconds));
            turn.BeginAnimation(RotateTransform.AngleProperty, Swing(tilt, seconds * 1.4));
        });
    }
}

/// <summary>Night sky with drifting clouds and a blimp you can poke. The top of the About page.</summary>
public class SkyBanner : Border
{
    public SkyBanner(string title, string line)
    {
        Height = 230;
        CornerRadius = new CornerRadius(14);
        Margin = new Thickness(0, 4, 0, 16);
        var dusk = Look.Fade(0, 0x24124A, 0x6A2A80, 0xC2458F, 0xF58A8F);
        dusk.EndPoint = new Point(1, 1);
        Background = dusk;

        var sky = new Canvas();
        var random = new Random(7);
        for (int i = 0; i < 34; i++)
        {
            var star = new System.Windows.Shapes.Ellipse { Width = 1 + random.NextDouble() * 1.8, Fill = Brushes.White, Opacity = 0.25 + random.NextDouble() * 0.6 };
            star.Height = star.Width;
            Canvas.SetLeft(star, random.NextDouble() * 980);
            Canvas.SetTop(star, random.NextDouble() * 105);
            sky.Children.Add(star);
        }
        foreach (var (x, y, size, seconds) in new[] { (60.0, 150.0, 1.0, 95.0), (420, 172, 1.4, 130), (700, 128, 0.8, 80), (860, 178, 1.2, 110) })
        {
            var cloud = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 14,34 A 14,14 0 0 1 20,8 A 20,20 0 0 1 56,4 A 16,16 0 0 1 84,16 A 10,10 0 0 1 88,34 Z"),
                Fill = Brushes.White, Opacity = 0.22, LayoutTransform = new ScaleTransform(size * 1.3, size * 1.3),
            };
            Canvas.SetTop(cloud, y);
            Canvas.SetLeft(cloud, x);
            sky.Children.Add(cloud);
            var drift = new TranslateTransform();
            cloud.RenderTransform = drift; // moving a finished picture is cheaper than laying it out again
            cloud.CacheMode = new BitmapCache(1.5);
            Look.WhileActive(cloud, on => // starts where it is drawn, goes round once, then repeats
                drift.BeginAnimation(TranslateTransform.XProperty, on
                    ? Look.Calm(new DoubleAnimationUsingKeyFrames
                    {
                        RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromSeconds(seconds),
                        KeyFrames =
                        {
                            new DiscreteDoubleKeyFrame(0, KeyTime.FromPercent(0)), new LinearDoubleKeyFrame(1000 - x, KeyTime.FromPercent((1000 - x) / 1160)),
                            new DiscreteDoubleKeyFrame(-160 - x, KeyTime.FromPercent((1000 - x) / 1160)), new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1)),
                        },
                    }) : null));
        }

        var blimp = Look.Blimp(170, Brushes.White, Look.Solid(0xD63A86));
        Look.Float(blimp, 7, 2.5, 3.2);
        var spin = new RotateTransform();
        var poke = new Grid { Children = { blimp }, RenderTransform = spin, RenderTransformOrigin = new Point(0.5, 0.5), Cursor = Cursors.Hand, Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 60, 10) };
        poke.MouseLeftButtonDown += (_, _) => { if (Look.Moves) spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.1)) { EasingFunction = new BackEase { Amplitude = 0.35, EasingMode = EasingMode.EaseInOut } }); };

        var name = new TextBlock { Text = title, FontSize = 40, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
        var text = new TextBlock { Text = line, FontSize = 14, Foreground = Brushes.White, Margin = new Thickness(2, 2, 0, 0) };
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(34, 0, 0, 8), Children = { name, text } };
        Child = new Grid { Children = { sky, words, poke } };
        SizeChanged += (_, _) => Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), 14, 14);
    }
}
