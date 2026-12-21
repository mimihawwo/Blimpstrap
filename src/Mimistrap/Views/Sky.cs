using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Mimistrap.Views;

/// <summary>A coloured sky with stars, drifting clouds and the blimp. Used on the About page, at the start and as a launch window.</summary>
public class Sky : Grid
{
    /// <summary>Id, name, and colours from the top left to the bottom right. All dark enough for white text on the left.</summary>
    public static readonly (string Id, string Name, int[] Colors)[] Palettes =
    {
        ("dusk", "Dusk", [0x24124A, 0x6A2A80, 0xC2458F, 0xF58A8F]),
        ("sunset", "Sunset", [0x3A1040, 0x9A2C55, 0xDD5B45, 0xF7A85A]),
        ("night", "Night", [0x070B20, 0x142252, 0x2A4390, 0x5B78C9]),
        ("aurora", "Northern lights", [0x061A26, 0x0B4650, 0x15806F, 0x5FC79A]),
        ("day", "Day", [0x1E5AA8, 0x3580CC, 0x5FA6E3, 0xA5D3F2]),
        ("candy", "Candy", [0x5B2AA8, 0x9A45C8, 0xDB62BE, 0xF99ABF]),
        ("mono", "Black and grey", [0x0B0B0D, 0x1D1E22, 0x383A41, 0x6A6D77]),
    };

    public static LinearGradientBrush Colors(string id)
    {
        var p = Palettes.FirstOrDefault(p => p.Id == id);
        var brush = Look.Fade(0, p.Colors ?? Palettes[0].Colors);
        brush.EndPoint = new Point(1, 1);
        return brush;
    }

    /// <summary>The blimp, for a scene that wants to move or decorate it.</summary>
    public Grid Blimp { get; }

    /// <param name="always">Keep moving when the window is not in front. Only for short scenes.</param>
    /// <param name="ad">A picture on the side of the blimp.</param>
    public Sky(double width, double height, string palette, double blimp, bool always = false, ImageSource? ad = null)
    {
        Background = Colors(palette);
        ClipToBounds = true;
        var back = new Canvas();
        var random = new Random(7);
        for (int i = 0; i < 38; i++)
        {
            var star = new System.Windows.Shapes.Ellipse { Width = 1 + random.NextDouble() * 1.8, Fill = Brushes.White, Opacity = 0.2 + random.NextDouble() * 0.6 };
            star.Height = star.Width;
            Canvas.SetLeft(star, random.NextDouble() * width);
            Canvas.SetTop(star, random.NextDouble() * height * 0.5);
            back.Children.Add(star);
        }
        foreach (var (fx, fy, size, seconds) in new[] { (0.06, 0.66, 1.0, 70.0), (0.43, 0.76, 1.4, 95), (0.71, 0.55, 0.8, 58), (0.88, 0.78, 1.2, 82) })
        {
            double x = fx * width, end = width + 30, lead = 200, first = (end - x) / (end + lead);
            var drift = new TranslateTransform();
            var cloud = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 14,34 A 14,14 0 0 1 20,8 A 20,20 0 0 1 56,4 A 16,16 0 0 1 84,16 A 10,10 0 0 1 88,34 Z"),
                Fill = Brushes.White, Opacity = 0.22, LayoutTransform = new ScaleTransform(size * 1.3, size * 1.3),
                RenderTransform = drift, CacheMode = new BitmapCache(1.5), // moving a finished picture is cheap
            };
            Canvas.SetLeft(cloud, x);
            Canvas.SetTop(cloud, fy * height);
            back.Children.Add(cloud);
            Look.WhileActive(cloud, on => // starts where it is drawn, goes round once, then repeats
                drift.BeginAnimation(TranslateTransform.XProperty, on ? new DoubleAnimationUsingKeyFrames
                {
                    RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromSeconds(seconds),
                    KeyFrames =
                    {
                        new DiscreteDoubleKeyFrame(0, KeyTime.FromPercent(0)), new LinearDoubleKeyFrame(end - x, KeyTime.FromPercent(first)),
                        new DiscreteDoubleKeyFrame(-lead - x, KeyTime.FromPercent(first)), new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1)),
                    },
                } : null), always);
        }
        Children.Add(back);

        var ship = Look.Blimp(blimp, Brushes.White, Look.Solid(palette == "mono" ? 0x3A3C44 : 0xD63A86), ad);
        Look.Float(ship, blimp * 0.045, 2.5, 2.6, always);
        Blimp = new Grid { Children = { ship }, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Children.Add(Blimp);
    }
}

/// <summary>The top of the About page. The blimp can be poked.</summary>
public class SkyBanner : Border
{
    public SkyBanner(string title, string line, string palette)
    {
        Height = 230;
        Margin = new Thickness(0, 4, 0, 16);
        var sky = new Sky(980, 230, palette, 170);
        var spin = new RotateTransform();
        sky.Blimp.HorizontalAlignment = HorizontalAlignment.Right;
        sky.Blimp.Margin = new Thickness(0, 0, 60, 10);
        sky.Blimp.Background = Brushes.Transparent;
        sky.Blimp.Cursor = System.Windows.Input.Cursors.Hand;
        sky.Blimp.RenderTransformOrigin = new Point(0.5, 0.5);
        sky.Blimp.RenderTransform = spin;
        sky.Blimp.MouseLeftButtonDown += (_, _) =>
        {
            if (Look.Moves) spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.1)) { EasingFunction = new BackEase { Amplitude = 0.35, EasingMode = EasingMode.EaseInOut } });
        };
        var name = new TextBlock { Text = title, FontSize = 40, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
        var text = new TextBlock { Text = line, FontSize = 14, Foreground = Brushes.White, Margin = new Thickness(2, 2, 0, 0) };
        sky.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(34, 0, 0, 8), Children = { name, text } });
        Child = sky;
        SizeChanged += (_, _) => Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), 14, 14);
    }
}

/// <summary>Covers the settings window for a moment while it opens. A click or key skips it.</summary>
public static class OpeningScene
{
    public static void Play(Grid over, Window window, string palette)
    {
        var sky = new Sky(window.Width, window.Height, palette, 230, always: true);
        var fly = new TranslateTransform(-window.Width * 0.75, 40);
        sky.Blimp.RenderTransform = fly;
        sky.Blimp.Margin = new Thickness(0, 0, 0, 130);
        var name = new TextBlock
        {
            Text = "Blimpstrap", FontSize = 46, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 170, 0, 0),
        };
        sky.Children.Add(name);
        Grid.SetRowSpan(sky, 9);
        Grid.SetColumnSpan(sky, 9);
        Panel.SetZIndex(sky, 100);
        over.Children.Add(sky);

        bool leaving = false;
        void Leave()
        {
            if (leaving) return;
            leaving = true;
            sky.IsHitTestVisible = false;
            var time = TimeSpan.FromMilliseconds(380);
            var fade = new DoubleAnimation(1, 0, time);
            fade.Completed += (_, _) => over.Children.Remove(sky);
            sky.BeginAnimation(UIElement.OpacityProperty, fade);
            fly.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(window.Width * 0.8, time) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } });
        }
        sky.MouseDown += (_, _) => Leave();
        window.PreviewKeyDown += (_, _) => Leave();
        window.ContentRendered += (_, _) => // only now is anything visible
        {
            var time = TimeSpan.FromMilliseconds(950);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            fly.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, time) { EasingFunction = ease });
            fly.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, time) { EasingFunction = ease });
            Look.Enter(name, 0, 16, 300, 450);
            var wait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1700) };
            wait.Tick += (_, _) => { wait.Stop(); Leave(); };
            wait.Start();
        };
    }
}
