using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace Mimistrap.Views;

/// <summary>How the sky looks: colours from the top left to the bottom right, and what is up there.</summary>
/// <param name="Stars">0..1, how clearly the stars show.</param>
/// <param name="Sun">0..1. <paramref name="Moon"/> is the same for the moon.</param>
/// <param name="Way">How far the sun or moon is on its way across, 0..1.</param>
public record SkyLook(Color[] Colors, double Stars, double Sun = 0, double Moon = 0, double Way = 0)
{
    /// <summary>The palette id that means "by the clock".</summary>
    public const string Time = "time";

    private static readonly (double Hour, double Stars, int[] Colors)[] Day =
    {
        (0, 1, [0x070B20, 0x142252, 0x2A4390, 0x5B78C9]),
        (4.5, 1, [0x070B20, 0x142252, 0x2A4390, 0x5B78C9]),
        (6.5, 0.2, [0x2B2A66, 0x6A4A94, 0xC0688F, 0xF3B08A]),
        (9, 0, [0x174E96, 0x2266B0, 0x4288CC, 0x86BCE8]),
        (16.5, 0, [0x174E96, 0x2266B0, 0x4288CC, 0x86BCE8]),
        (19, 0.1, [0x3A1040, 0x9A2C55, 0xDD5B45, 0xF7A85A]),
        (21, 0.6, [0x1B1248, 0x4A2478, 0x8E3F8C, 0xD0708E]),
        (22.5, 1, [0x070B20, 0x142252, 0x2A4390, 0x5B78C9]),
        (24, 1, [0x070B20, 0x142252, 0x2A4390, 0x5B78C9]),
    };

    /// <param name="hour">0..24. Only used when the palette is <see cref="Time"/>.</param>
    public static SkyLook Of(string palette, double hour)
    {
        if (palette != Time)
        {
            var p = Sky.Palettes.FirstOrDefault(p => p.Id == palette);
            return new((p.Colors ?? Sky.Palettes[0].Colors).Select(Rgb).ToArray(), palette == "day" ? 0.25 : 1);
        }
        hour = (hour % 24 + 24) % 24;
        int next = Array.FindIndex(Day, k => k.Hour > hour);
        var (a, b) = (Day[next - 1], Day[next]);
        double t = (hour - a.Hour) / (b.Hour - a.Hour);
        t = t * t * (3 - 2 * t);
        const double rise = 6, set = 20; // the moon is up while the sun isn't
        bool day = hour is >= rise and < set;
        double way = day ? (hour - rise) / (set - rise) : ((hour - set + 24) % 24) / (24 - set + rise);
        double light = Math.Clamp(Math.Min(way, 1 - way) * 12, 0, 1); // fades in and out at the ends of its way
        return new(a.Colors.Zip(b.Colors, (x, y) => Mix(Rgb(x), Rgb(y), t)).ToArray(), a.Stars + (b.Stars - a.Stars) * t, day ? light : 0, day ? 0 : light, way);
    }

    /// <summary>Colour of the dark parts behind text: the sky's own darkest colour, darker.</summary>
    public Color Shade => Mix(Colors[0], System.Windows.Media.Colors.Black, 0.55);

    /// <summary>The lightest thing that can be behind text at this place (0..1 from the top left): the sky with a cloud on it.</summary>
    /// <param name="shade">Strength of <see cref="Sky.Shade"/> there.</param>
    public Color Behind(double x, double y, double shade)
    {
        double t = (x + y) / 2 * (Colors.Length - 1);
        int i = Math.Min((int)t, Colors.Length - 2);
        return Mix(Mix(Mix(Colors[i], Colors[i + 1], t - i), System.Windows.Media.Colors.White, Sky.Cloud), Shade, shade);
    }

    private static Color Rgb(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    private static Color Mix(Color a, Color b, double t)
    {
        byte Part(byte x, byte y) => (byte)Math.Round(x + (y - x) * t);
        return Color.FromRgb(Part(a.R, b.R), Part(a.G, b.G), Part(a.B, b.B));
    }
}

/// <summary>
/// A coloured sky with stars, drifting clouds and the blimp. Used on the About page, at the start, in the setup and as a launch window.
/// Everything in it moves by one clock, and only by transforms on finished pictures.
/// </summary>
public class Sky : Grid
{
    /// <summary>Id, name, and colours from the top left to the bottom right.</summary>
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

    /// <summary>Strength of a cloud and of the shade behind text.</summary>
    public const double Cloud = 0.22, TextShade = 0.52;
    /// <summary>Settable, so any hour can be looked at.</summary>
    public static Func<double> Hour { get; set; } = () => DateTime.Now.TimeOfDay.TotalHours;

    private double _width, _height;
    private readonly double _size;
    private readonly List<(UIElement What, double X, double Y, double Up)> _places = new(); // as parts of the sky, for another size
    private readonly GradientStop[] _stops = Enumerable.Range(0, 4).Select(i => new GradientStop(Colors.Black, i / 3.0)).ToArray();
    private readonly Canvas _stars = new() { CacheMode = new BitmapCache(1.5) };
    private readonly Canvas _sun = new() { CacheMode = new BitmapCache(1.5) }, _moon = new() { CacheMode = new BitmapCache(1.5) };
    private readonly SolidColorBrush _lines = new();
    private readonly List<(GradientStop Stop, double Strength)> _shades = new();
    private readonly List<(TranslateTransform Move, double X, double Seconds)> _clouds = new();
    private readonly Airship _airship;
    private readonly TranslateTransform _move = new();
    private readonly RotateTransform _tilt = new();
    private readonly ScaleTransform _distance = new();
    private TimeSpan _last;
    private double _age, _drift, _turns, _painted;
    private string _palette;
    private readonly bool _always;

    /// <summary>The blimp, for a scene that wants to move it with its own transform.</summary>
    public Grid Blimp { get; }
    /// <summary>Distance from the blimp's normal place, to the right.</summary>
    public double Away { get; set; }
    /// <summary>0..1: smaller and higher up, for the back of a circle.</summary>
    public double Far { get; set; }
    /// <summary>Angle of the nose, seen from above. See <see cref="Airship.Pose"/>.</summary>
    public double Heading { get; set; }
    /// <summary>0..1: the propeller and the tilt.</summary>
    public double Power { get; set; } = 0.15;
    /// <summary>Speed of the clouds.</summary>
    public double Wind { get; set; } = 1;
    public bool Running { get; private set; }
    /// <summary>Before each picture, with the seconds since the last one.</summary>
    public event Action<double>? Frame;

    public string Palette { get => _palette; set { _palette = value; Paint(); } }

    /// <param name="always">Keep moving when the window is not in front. Only for short scenes.</param>
    public Sky(double width, double height, string palette, double blimp, bool always = false)
    {
        (_width, _height, _size, _palette, _always) = (width, height, blimp, palette, always);
        Background = new LinearGradientBrush(new GradientStopCollection(_stops), new Point(0, 0), new Point(1, 1));
        ClipToBounds = true;
        var back = new Canvas();
        var random = new Random(7);
        for (int i = 0; i < 38; i++)
        {
            var star = new Ellipse { Width = 1 + random.NextDouble() * 1.8, Fill = Brushes.White, Opacity = 0.2 + random.NextDouble() * 0.6 };
            star.Height = star.Width;
            _stars.Children.Add(star);
            _places.Add((star, random.NextDouble(), random.NextDouble() * 0.5, 0));
        }
        back.Children.Add(_stars);

        double light = Math.Min(height * 0.13, 58);
        var glow = new RadialGradientBrush(Color.FromArgb(150, 255, 236, 190), Color.FromArgb(0, 255, 226, 170));
        Put(_sun, new Ellipse { Width = light * 4, Height = light * 4, Fill = glow }, -light * 2, -light * 2);
        Put(_sun, new Ellipse { Width = light, Height = light, Fill = Look.Solid(0xFFF1C9) }, -light / 2, -light / 2);
        var moon = new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(new Point(), light * 0.45, light * 0.45), new EllipseGeometry(new Point(light * 0.24, -light * 0.1), light * 0.4, light * 0.4));
        _moon.Children.Add(new Path { Data = moon, Fill = Look.Solid(0xEDF1FF) });
        back.Children.Add(_sun);
        back.Children.Add(_moon);

        foreach (var (fx, fy, size, seconds) in new[] { (0.06, 0.66, 1.0, 70.0), (0.43, 0.76, 1.4, 95), (0.71, 0.55, 0.8, 58), (0.88, 0.78, 1.2, 82) })
        {
            var drift = new TranslateTransform();
            var cloud = new Path
            {
                Data = Geometry.Parse("M 14,50 A 14,14 0 0 1 20,24 A 20,20 0 0 1 56,20 A 16,16 0 0 1 84,32 A 10,10 0 0 1 88,50 Z"),
                Fill = Brushes.White, Opacity = Cloud, LayoutTransform = new ScaleTransform(size * 1.3, size * 1.3),
                RenderTransform = drift, CacheMode = new BitmapCache(1.5), // moving a finished picture is cheap
            };
            back.Children.Add(cloud);
            _places.Add((cloud, 0, fy, 16 * size * 1.3)); // its top is 16 lower inside the shape, or it would be cut off
            _clouds.Add((drift, fx, seconds));
        }
        Children.Add(back);

        _airship = new Airship(blimp, _lines) { RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new TransformGroup { Children = { _tilt, _distance, _move } } };
        Blimp = new Grid { Children = { _airship }, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Children.Add(Blimp);
        Resize(width, height);

        Look.WhileActive(this, on =>
        {
            if (on == Running) return;
            Running = on;
            if (on) { Paint(); _last = default; CompositionTarget.Rendering += Tick; }
            else CompositionTarget.Rendering -= Tick;
        }, always);
    }

    /// <summary>Darkens the sky and the clouds, but not the blimp, from nothing at one place to <see cref="TextShade"/> at the other (0..1), so white text stays readable.</summary>
    public Rectangle Shade(double from, double to, bool across = false)
    {
        var stops = new GradientStopCollection();
        foreach (var t in new[] { 0, 0.25, 0.5, 0.75, 1 }) // eased, or its edge would show as a line
        {
            var stop = new GradientStop(Colors.Transparent, from + (to - from) * t);
            stops.Add(stop);
            _shades.Add((stop, t * t * (3 - 2 * t) * TextShade));
        }
        var shade = new Rectangle { Fill = new LinearGradientBrush(stops, new Point(0, 0), across ? new Point(1, 0) : new Point(0, 1)), IsHitTestVisible = false };
        Children.Insert(1, shade);
        Paint();
        return shade;
    }

    /// <summary>Spreads the sky over another size. Stars, clouds and the blimp keep theirs.</summary>
    public void Resize(double width, double height)
    {
        (_width, _height) = (width, height);
        foreach (var (what, x, y, up) in _places)
        {
            Canvas.SetLeft(what, x * width);
            Canvas.SetTop(what, y * height - up);
        }
        Paint();
        Pose();
    }

    private static void Put(Canvas on, UIElement e, double x, double y)
    {
        Canvas.SetLeft(e, x);
        Canvas.SetTop(e, y);
        on.Children.Add(e);
    }

    private void Tick(object? sender, EventArgs e)
    {
        // the time of the picture that is being made, so every step fits the screen. A clock of our own would make it shake.
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now == _last) return; // asked twice for the same picture
        // A sky that stays open saves power on fast screens. A short scene must not: leaving pictures out makes WPF uneven.
        if (!_always && _last != default && (now - _last).TotalMilliseconds < 10) return;
        double dt = _last == default ? 0 : Math.Min((now - _last).TotalSeconds, 0.1);
        _last = now;
        _age += dt;
        Frame?.Invoke(dt);
        _drift += dt * Wind;
        _turns += dt * (0.4 + 4.5 * Power);
        if (_palette == SkyLook.Time && _age - _painted > 20) Paint();
        Pose();
    }

    /// <summary>Puts everything where the numbers say.</summary>
    public void Pose()
    {
        const double lead = 200;
        foreach (var (move, x, seconds) in _clouds) move.X = (x * _width + lead + _drift * (_width + lead + 30) / seconds) % (_width + lead + 30) - lead;
        _airship.Pose(Heading, _turns);
        _move.X = Away;
        _move.Y = -_size * (0.035 * Math.Sin(_age * 1.2) + 0.2 * Far);
        _distance.ScaleX = _distance.ScaleY = 1 - 0.32 * Far;
        _tilt.Angle = 5 * Power * Math.Cos(Heading) + 1.5 * Math.Sin(_age * 0.85);
    }

    private void Paint()
    {
        _painted = _age;
        var look = SkyLook.Of(_palette, Hour());
        for (int i = 0; i < _stops.Length; i++) _stops[i].Color = look.Colors[i];
        foreach (var (stop, strength) in _shades) stop.Color = Color.FromArgb((byte)(strength * 255), look.Shade.R, look.Shade.G, look.Shade.B);
        _lines.Color = Look.Solid(_palette == "mono" ? 0x3A3C44 : 0xD63A86).Color;
        (_stars.Opacity, _sun.Opacity, _moon.Opacity) = (look.Stars, look.Sun, look.Moon);
        foreach (var light in new[] { _sun, _moon }) // right of the texts
        {
            Canvas.SetLeft(light, _width * (0.68 + 0.22 * look.Way));
            Canvas.SetTop(light, _height * (0.42 - 0.22 * Math.Sin(look.Way * Math.PI)));
        }
    }
}

/// <summary>The top of the About page. The blimp can be poked.</summary>
public class SkyBanner : Border
{
    /// <param name="palette">Asked again each time the page is shown, because it can change on another page.</param>
    public SkyBanner(string title, string line, Func<string> palette)
    {
        Height = 230;
        Margin = new Thickness(0, 4, 0, 16);
        var sky = new Sky(980, 230, palette(), 170);
        sky.Shade(0.75, 0.45, across: true);
        sky.Loaded += (_, _) => sky.Palette = palette();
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
    /// <param name="arrive">False when the blimp is already there, because another window just showed it.</param>
    public static void Play(Grid over, Window window, string palette, bool arrive = true)
    {
        var sky = new Sky(window.Width, window.Height, palette, 230, always: true) { Power = 0.5 };
        sky.Shade(0.15, 0.62);
        var fly = new TranslateTransform();
        sky.Blimp.RenderTransform = fly;
        var name = new TextBlock
        {
            Text = "Blimpstrap", FontSize = 46, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Opacity = Look.Moves ? 0 : 1,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        sky.Children.Add(name);
        Grid.SetRowSpan(sky, 9);
        Grid.SetColumnSpan(sky, 9);
        Panel.SetZIndex(sky, 100);
        double wide = 0;
        void Fit(double width, double height)
        {
            if (width <= 0 || height <= 0) return;
            wide = width;
            sky.Resize(width, height);
            // the sky gets more room on a large window, the blimp and the name only grow a little
            double grow = Math.Clamp(Math.Min(width / 1080, height / 770), 0.7, 1.25);
            sky.Blimp.LayoutTransform = name.LayoutTransform = new ScaleTransform(grow, grow);
            sky.Blimp.Margin = new Thickness(0, 0, 0, 130 * grow);
            name.Margin = new Thickness(0, 170 * grow, 0, 0);
        }
        Fit(window.Width, window.Height);
        sky.SizeChanged += (_, e) => Fit(e.NewSize.Width, e.NewSize.Height); // a maximized window only knows its size once it is open
        if (arrive) sky.Blimp.Opacity = 0; // until it is outside of the window's real size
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
            fly.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(wide * 0.8, time) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } });
        }
        sky.MouseDown += (_, _) => Leave();
        window.PreviewKeyDown += (_, _) => Leave();
        window.ContentRendered += (_, _) => // only now is anything visible
        {
            var time = TimeSpan.FromMilliseconds(950);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            if (!arrive) { Look.Later(250, Leave); return; }
            sky.Blimp.Opacity = 1;
            (fly.X, fly.Y) = (-wide * 0.5 - 230, 40);
            fly.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, time) { EasingFunction = ease });
            fly.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, time) { EasingFunction = ease });
            Look.Enter(name, 0, 16, 300, 450);
            Look.Later(1700, Leave);
        };
    }
}
