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

    private static readonly string[] Accent =
    { "AccentFillColorDefaultBrush", "AccentFillColorSecondaryBrush", "AccentFillColorTertiaryBrush", "TextOnAccentFillColorPrimaryBrush", "TextOnAccentFillColorSecondaryBrush",
        "AccentButtonBackground", "AccentButtonBackgroundPointerOver", "AccentButtonBackgroundPressed", "AccentButtonForeground", "AccentButtonForegroundPointerOver", "AccentButtonForegroundPressed",
        "SliderTrackValueFill", "SliderTrackValueFillPointerOver", "SliderTrackValueFillPressed", "SliderThumbBackground", "SliderThumbBackgroundPointerOver", "SliderThumbBackgroundPressed",
        "ComboBoxItemPillFillBrush", "TextControlFocusedBorderBrush", "DataGridRowSelectedBackgroundThemeBrush", "DataGridRowSelectedForegroundThemeBrush" };
    private static readonly int[] AccentColours = { 0xD63A86, 0xC43179, 0xAE2A6B, 0xFFFFFF, 0xFFE3F1, 0xD63A86, 0xC43179, 0xAE2A6B, 0xFFFFFF, 0xFFFFFF, 0xFFE3F1, 0xD63A86, 0xC43179, 0xAE2A6B, 0xD63A86, 0xC43179, 0xAE2A6B, 0xD63A86, 0xD63A86, 0x7A2A5E, 0xFFFFFF };

    /// <summary>Blimpstrap's own accent. A window with its own theme needs it too, because that theme comes with the blue one.</summary>
    public static void Pink(ResourceDictionary r)
    {
        if (SystemParameters.HighContrast) return;
        foreach (var (key, rgb) in Accent.Zip(AccentColours)) r[key] = Solid(rgb);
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
        var dark = _theme == "Dark" || _theme != "Light" && Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;
        Pink(r);
        r["ComboBoxDropDownBackground"] = Solid(dark ? 0x241A3A : 0xFFFBFD);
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
