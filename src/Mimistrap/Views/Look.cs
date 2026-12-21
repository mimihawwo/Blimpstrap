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
    private static AppColours _colours = AppColours.All[0];
    /// <summary>The app is dark right now, chosen here or by Windows.</summary>
    public static bool Dark => _theme == "Dark" || _theme != "Light" && Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;

    public static void Apply(string theme, string colours)
    {
        (_theme, _colours) = (theme, AppColours.Get(colours));
        if (!_listening)
        {
            _listening = true;
            SystemEvents.UserPreferenceChanged += (_, e) => { if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Accessibility) Application.Current?.Dispatcher.BeginInvoke(Colour); };
        }
        Colour();
    }

    private static readonly string[] Accent =
    { "AccentFillColorDefaultBrush", "AccentFillColorSecondaryBrush", "AccentFillColorTertiaryBrush", "TextOnAccentFillColorPrimaryBrush", "TextOnAccentFillColorSecondaryBrush",
        "AccentButtonBackground", "AccentButtonBackgroundPointerOver", "AccentButtonBackgroundPressed", "AccentButtonForeground", "AccentButtonForegroundPointerOver", "AccentButtonForegroundPressed",
        "SliderTrackValueFill", "SliderTrackValueFillPointerOver", "SliderTrackValueFillPressed", "SliderThumbBackground", "SliderThumbBackgroundPointerOver", "SliderThumbBackgroundPressed",
        "ComboBoxItemPillFillBrush", "TextControlFocusedBorderBrush", "DataGridRowSelectedBackgroundThemeBrush", "DataGridRowSelectedForegroundThemeBrush" };
    /// <summary>For each of those: 0 to 2 = the accent, normal, pointed at and pressed. 3 = white, 4 = a softer white, 5 = the selected page.</summary>
    private static readonly int[] AccentColours = { 0, 1, 2, 3, 4, 0, 1, 2, 3, 3, 4, 0, 1, 2, 0, 1, 2, 0, 0, 5, 3 };

    /// <summary>The chosen accent. A window with its own theme needs it too, because that theme comes with the blue one.</summary>
    public static void Tint(ResourceDictionary r)
    {
        if (SystemParameters.HighContrast) return;
        foreach (var (key, which) in Accent.Zip(AccentColours))
            r[key] = Solid(which switch { < 3 => _colours.Accent[which], 3 => 0xFFFFFF, 4 => 0xF3E6EE, _ => _colours.Chosen[0] });
    }

    private static void Colour()
    {
        var r = Application.Current.Resources;
        if (SystemParameters.HighContrast) // those colours are chosen for someone's eyes, so they win
        {
            foreach (var key in Accent) r.Remove(key);
            r.Remove("ComboBoxDropDownBackground");
            r["SkyBrush"] = SystemColors.WindowBrush;
            r["NavSelectedBrush"] = SystemColors.HighlightBrush;
            r["NavSelectedTextBrush"] = SystemColors.HighlightTextBrush;
            r["NavHoverBrush"] = Brushes.Transparent;
            return;
        }
        bool dark = Dark;
        var accent = Rgb(_colours.Accent[0]);
        Tint(r);
        r["ComboBoxDropDownBackground"] = new SolidColorBrush(dark ? Mix(Rgb(_colours.Dark[1]), Colors.White, 0.05) : Rgb(_colours.Light[0]));
        r["SkyBrush"] = Fade(90, dark ? _colours.Dark : _colours.Light);
        r["NavSelectedBrush"] = dark ? Fade(0, _colours.Chosen) : new LinearGradientBrush(Mix(Rgb(_colours.Light[1]), accent, 0.28), Mix(Rgb(_colours.Light[1]), accent, 0.1), 0);
        r["NavSelectedTextBrush"] = new SolidColorBrush(dark ? Colors.White : Mix(accent, Colors.Black, 0.62));
        r["NavHoverBrush"] = new SolidColorBrush(dark ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(28, accent.R, accent.G, accent.B));
    }

    public static SolidColorBrush Solid(int rgb) => new(Rgb(rgb));
    private static Color Rgb(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    private static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    public static LinearGradientBrush Fade(double angle, params int[] rgb)
    {
        var stops = new GradientStopCollection(rgb.Select((c, i) => new GradientStop(Rgb(c), i / (double)Math.Max(1, rgb.Length - 1))));
        return new LinearGradientBrush(stops, angle);
    }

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

    public static void Later(int ms, Action run)
    {
        var wait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        wait.Tick += (_, _) => { wait.Stop(); run(); };
        wait.Start();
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

    /// <summary>Runs an endless animation only while its window is in front, so nothing is drawn behind a game.</summary>
    public static void WhileActive(FrameworkElement e, Action<bool> run, bool always = false)
    {
        Window? window = null;
        void Update(object? sender, EventArgs args) => run(window is not null && (always || window.IsActive) && Moves);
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
}
