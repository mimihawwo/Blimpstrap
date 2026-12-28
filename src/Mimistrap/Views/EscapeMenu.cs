using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Mimistrap.Views;

/// <summary>Where Roblox's menu is inside its window, in pixels, and which of its tabs is open.</summary>
public readonly record struct MenuSpot(double Left, double Top, double Width, double Height, int Tab, int Tabs)
{
    /// <summary>Whole pixels that cover all of it.</summary>
    public (int Left, int Top, int Width, int Height) Pixels =>
        ((int)Math.Round(Left), (int)Math.Floor(Top), (int)Math.Round(Width), (int)Math.Ceiling(Top + Height) - (int)Math.Floor(Top));
}

/// <summary>
/// Finds today's centre menu in a picture of the game. The sizes are from Roblox's own scripts (client 0.751): SettingsHub.onScreenSizeChanged,
/// SettingsPageFactory, Settings/Theme and CoreScriptsCommon.Constants.InGameMenu. In Roblox's units:
/// a black panel, 840 wide, see-through, with its middle 10 below the middle of the window. In it a row of 4 or 5 equal tabs (800 x 60),
/// the page (150 to 600 high), and a row of 3 buttons (800 x 60) with 14 below it. The open tab has a solid white line, 2 high, at its lower edge.
/// </summary>
public static class RobloxMenu
{
    public const double PanelWidth = 840, Side = 20, Inner = 800, Row = 60, Below = 14, LowerThanMiddle = 10, LineHeight = 2;
    /// <summary>Free of icons and text: this far above the line.</summary>
    private const double EmptyFrom = 11, EmptyTo = 3;
    /// <summary>The panel lets 30% of the game through. White snow behind it is still darker than this. ReShade can dim and tint the white tab line slightly.</summary>
    private const int Dark = 92, White = 180, WhiteTint = 50;

    /// <summary>All of the menu, for a window this high. The strip that Roblox keeps free at the top is 36 or 58 high, and other values are possible.</summary>
    public static double HeightIn(double window, double topStrip) => Row * 2 + Below + Math.Clamp((window - topStrip) * 0.9 - Row * 4, 150, 600);

    /// <summary>Returns null whenever the picture is not exactly that menu: closed, still moving, a question on top of it, another layout.</summary>
    /// <param name="take">Takes a picture of a part of the game's window.</param>
    public static MenuSpot? Find(int width, int height, double scale, Func<int, int, int, int, ScreenPicture?> take)
    {
        double w = width / scale, h = height / scale;
        if (h < 420 || w < PanelWidth + 20 || w < h) return null; // upright and tiny windows have another layout
        double most = HeightIn(h, 0) + 18, least = HeightIn(h, 64) - 6;
        double LineAt(double menu) => h / 2 + LowerThanMiddle - menu / 2 + Row;
        int left = (int)Math.Round((w - PanelWidth) / 2 * scale), across = (int)Math.Round(PanelWidth * scale);
        int top = Math.Max(0, (int)Math.Floor((LineAt(most) - EmptyFrom - LineHeight - 1) * scale)), bottom = Math.Min(height, (int)Math.Ceiling((LineAt(least) + 2) * scale));
        if (bottom - top < 8 || take(left, top, across, bottom - top) is not { } p) return null;

        for (int y = (int)Math.Ceiling(EmptyFrom * scale); y < p.Height; y++)
        {
            if (OpenTab(p, y, scale) is not { } open) continue;
            int rows = 1;
            while (y + rows < p.Height && OpenTab(p, y + rows, scale) == open) rows++;
            double line = LineHeight * scale;
            if (rows < Math.Max(1, Math.Floor(line) - 1) || rows > Math.Ceiling(line) + 1 || !IsPanel(p, y, scale)) return null;
            // between two pixels its first and last row are only grey
            double menuTop = top + y + rows + (rows < Math.Floor(line) ? 0.5 : 0) - Row * scale, menu = 2 * ((h / 2 + LowerThanMiddle) * scale - menuTop);
            return new(left, menuTop, across, menu, open.Tab, open.Tabs);
        }
        return null;
    }

    /// <summary>Reset Character. Games can turn it off, and its letters are then only half as bright.</summary>
    /// <param name="take">Takes a picture of a part of the game's window.</param>
    public static bool CanReset(MenuSpot spot, double scale, Func<int, int, int, int, ScreenPicture?> take)
    {
        double button = (Inner - 16) / 3;
        return take((int)(spot.Left + (Side + button + 8 + 60) * scale), (int)(spot.Top + spot.Height - (Below + Row / 2 + 12) * scale), (int)((button - 120) * scale), (int)(24 * scale)) is not { } p
            || p.Pixels.Any(c => ScreenPicture.Split(c) is var (r, g, b) && Math.Min(r, Math.Min(g, b)) >= White);
    }

    /// <summary>White under exactly one tab and nowhere else in this row of pixels.</summary>
    private static (int Tab, int Tabs)? OpenTab(ScreenPicture p, int y, double scale)
    {
        int from = (int)(Side * scale), to = Math.Min(p.Width, (int)((Side + Inner) * scale)), all = 0;
        for (int x = from; x < to; x++) if (IsWhite(p[x, y])) all++;
        if (all < Inner / 5 * scale * 0.8) return null;
        foreach (int tabs in new[] { 5, 4 })
            for (int tab = 0; tab < tabs; tab++)
            {
                double wide = Inner / tabs, start = Side + tab * wide + 3;
                int a = (int)Math.Ceiling(start * scale) + 1, b = (int)Math.Floor((start + wide - 2) * scale) - 1, on = 0;
                for (int x = a; x < b && x < p.Width; x++) if (IsWhite(p[x, y])) on++;
                // the mouse pointer may be on the line, and ReShade can soften the ends of the tab underline
                if (on >= (b - a) * 0.78 && all - on <= 4 * scale + 4) return (tab, tabs);
            }
        return null;
    }

    /// <summary>The empty part above the line and both edges must be as dark as the panel.</summary>
    private static bool IsPanel(ScreenPicture p, int line, double scale)
    {
        int all = 0, dark = 0;
        for (int y = line - (int)(EmptyFrom * scale); y < line - (int)(EmptyTo * scale); y++)
            for (int x = (int)(4 * scale); x < p.Width - (int)(4 * scale); x++, all++)
                if (IsDark(p[x, y])) dark++;
        if (all == 0 || dark < all * 0.93) return false;
        (all, dark) = (0, 0);
        for (int y = Math.Max(0, line - (int)(EmptyFrom * scale)); y < p.Height; y++)
            for (int x = (int)(4 * scale); x < (int)(16 * scale); x++, all += 2)
                dark += (IsDark(p[x, y]) ? 1 : 0) + (IsDark(p[p.Width - 1 - x, y]) ? 1 : 0);
        return dark >= all * 0.9;
    }

    private static bool IsWhite(int c) => ScreenPicture.Split(c) is var (r, g, b)
        && Math.Min(r, Math.Min(g, b)) >= White
        && Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) <= WhiteTint;
    private static bool IsDark(int c) => ScreenPicture.Split(c) is var (r, g, b) && Math.Max(r, Math.Max(g, b)) <= Dark;
}

/// <summary>
/// The menu of 2015 to 2020, drawn exactly over today's. Tabs and buttons are in today's order, because the clicks go through to them.
/// Its icons are read from the player's own Roblox. Sizes and colours are from Roblox's Core-Scripts of 2018 (Apache 2.0) and screenshots.
/// </summary>
public sealed class EscapeMenuSkin : Viewbox
{
    /// <summary>There was no panel. One layer made the whole game dark.</summary>
    public const int ShadeColour = 0x292929;
    public const double ShadeAlpha = 0.8;
    private const int Slate = 0x4E5460, Blue = 0x32B5FF;
    private static readonly FontFamily Letters = new(new Uri("pack://application:,,,/Blimpstrap;component/Assets/Loading/"), "./#Source Sans Pro");

    private static readonly (string Name, string Icon, double Width, double Height) Players = ("Players", "PlayersTabIcon", 37, 37), Options = ("Settings", "GameSettingsTab", 34, 34),
        Record = ("Record", "RecordTab", 34, 33), Report = ("Report", "ReportAbuseTab", 30, 36), Help = ("Help", "HelpTab", 34, 34);
    private static readonly (string Name, string Key, string Icon)[] Buttons = [("Leave Game", "L", "LeaveIcon"), ("Reset Character", "R", "ResetIcon"), ("Resume Game", "ESC", "EscapeIcon")];
    private const double Gap = 8, ButtonWidth = (RobloxMenu.Inner - 2 * Gap) / 3;

    private readonly Canvas _drawing = new() { Width = RobloxMenu.PanelWidth };
    private readonly Border[] _buttons = new Border[Buttons.Length];
    private readonly Func<string, ImageSource?> _icon;
    private readonly Dictionary<string, ImageSource?> _icons = [];
    private (double Height, int Tab, int Tabs, bool Reset) _shown;
    private int _pointed = -1;

    /// <param name="icon">Reads a picture from Roblox's textures\ui folder.</param>
    public EscapeMenuSkin(Func<string, ImageSource?> icon)
    {
        _icon = icon;
        Stretch = Stretch.Fill;
        Child = _drawing;
    }

    /// <param name="height">In Roblox's units, like <see cref="RobloxMenu.PanelWidth"/>.</param>
    public void Show(double height, int tab, int tabs, bool canReset = true)
    {
        if (_shown == (height, tab, tabs, canReset)) return;
        _shown = (height, tab, tabs, canReset);
        _pointed = -1;
        _drawing.Children.Clear();
        _drawing.Height = height;
        var all = new RectangleGeometry(new Rect(0, 0, RobloxMenu.PanelWidth, height));
        // today's panel is black. This makes it as grey as the layer around it, and hides its round corners
        var panel = new RectangleGeometry(all.Rect, 10, 10);
        Add(new System.Windows.Shapes.Path { Fill = Colour(0xCDCDCD, 0.16), Data = panel }, 0, 0);
        Add(new System.Windows.Shapes.Path { Fill = Colour(ShadeColour, ShadeAlpha), Data = Geometry.Combine(all, panel, GeometryCombineMode.Exclude, null) }, 0, 0);

        Add(new Border { Width = RobloxMenu.Inner, Height = RobloxMenu.Row, CornerRadius = new(4), Background = Look.Solid(Slate) }, RobloxMenu.Side, 0);
        var names = tabs == 5 ? new[] { Players, Options, Record, Report, Help } : [Players, Options, Report, Help];
        double wide = RobloxMenu.Inner / tabs;
        for (int i = 0; i < names.Length; i++)
        {
            var (name, file, w, h) = names[i];
            double left = RobloxMenu.Side + i * wide, seen = i == tab ? 1 : 0.5;
            Add(Picture(@"Settings\MenuBarIcons\" + file, w, h, seen), left + 33 - w / 2, (RobloxMenu.Row - h) / 2);
            Add(Text(name, wide - 64, TextAlignment.Left, seen), left + 60, 15);
        }
        Add(new Border { Width = wide, Height = 6, CornerRadius = new(2), Background = Look.Solid(Blue) }, RobloxMenu.Side + tab * wide, RobloxMenu.Row - 6);

        for (int i = 0; i < Buttons.Length; i++)
        {
            double left = RobloxMenu.Side + i * (ButtonWidth + Gap), top = height - RobloxMenu.Below - RobloxMenu.Row;
            _buttons[i] = new Border
            {
                Width = ButtonWidth, Height = RobloxMenu.Row, CornerRadius = new(4), Background = Look.Solid(Slate),
                Effect = new DropShadowEffect { BlurRadius = 4, ShadowDepth = 2, Direction = 270, Opacity = 0.5 },
            };
            Add(_buttons[i], left, top);
            double seen = i == 1 && !canReset ? 0.5 : 1;
            var key = Picture(@"Settings\Help\" + Buttons[i].Icon, 48, 48, seen);
            Add(key.Source is not null ? key : new Border { Width = 48, Height = 48, CornerRadius = new(3), BorderThickness = new(3), BorderBrush = Brushes.White, Child = Text(Buttons[i].Key, 42, TextAlignment.Center, seen, 6) }, left + 9, top + 6);
            Add(Text(Buttons[i].Name, ButtonWidth - 64, TextAlignment.Center, seen), left + 62, top + 15);
        }
    }

    /// <summary>The button under the mouse turns blue, as it did. The point is in Roblox's units from the corner of the menu.</summary>
    public void Point(double x, double y)
    {
        double inside = x - RobloxMenu.Side, top = _shown.Height - RobloxMenu.Below - RobloxMenu.Row;
        int at = y >= top && y < top + RobloxMenu.Row && inside >= 0 && inside < RobloxMenu.Inner && inside % (ButtonWidth + Gap) < ButtonWidth ? (int)(inside / (ButtonWidth + Gap)) : -1;
        if (at == 1 && !_shown.Reset) at = -1;
        if (at == _pointed) return;
        if (_pointed >= 0) _buttons[_pointed].Background = Look.Solid(Slate);
        if (at >= 0) _buttons[at].Background = Look.Solid(Blue);
        _pointed = at;
    }

    /// <summary>Roblox's own mouse pointer is part of the game's picture, so it can only be seen through the page.</summary>
    public bool Hides(double x, double y) => x < 0 || x > RobloxMenu.PanelWidth || y < RobloxMenu.Row || y > _shown.Height - RobloxMenu.Below - RobloxMenu.Row;

    private void Add(FrameworkElement e, double x, double y)
    {
        Canvas.SetLeft(e, x);
        Canvas.SetTop(e, y);
        _drawing.Children.Add(e);
    }

    private Image Picture(string name, double w, double h, double opacity)
    {
        if (!_icons.TryGetValue(name, out var source)) _icons[name] = source = _icon(name);
        var image = new Image { Source = source, Width = w, Height = h, Stretch = Stretch.Uniform, Opacity = opacity };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        return image;
    }

    private static TextBlock Text(string text, double width, TextAlignment alignment, double opacity, double top = 0) => new()
    {
        Text = text, Width = width, Margin = new(0, top, 0, 0), TextAlignment = alignment, Opacity = opacity, FontFamily = Letters, FontWeight = FontWeights.Bold, FontSize = 20,
        Foreground = Brushes.White, LineHeight = 29, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
    };

    private static SolidColorBrush Colour(int rgb, double alpha) => new(Color.FromArgb((byte)(alpha * 255), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
}
