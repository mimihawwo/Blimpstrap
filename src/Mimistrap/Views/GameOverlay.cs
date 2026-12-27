using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Mimistrap.Core;

namespace Mimistrap.Views;

/// <summary>
/// Old parts of Roblox that are no longer in it, drawn in ordinary windows on top of the game: the joining screens, the wide top bar and the menu of 2015.
/// Clicks go through to Roblox. Nothing in Roblox is changed or read, except its log, the place of its window and what the screen shows there.
/// </summary>
public sealed class GameOverlay : IDisposable
{
    private static readonly TimeSpan Fade = TimeSpan.FromSeconds(0.3);
    /// <summary>A message like "this game is full" must never stay hidden behind the drawing.</summary>
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(12), LongestJoin = TimeSpan.FromSeconds(25);

    private readonly Func<IntPtr> _roblox;
    private readonly string? _style;
    private readonly bool _topBar, _oldMenu, _unscaled;
    private readonly DispatcherTimer _timer;
    private OverlayWindow? _joining;
    private JoiningScreen? _screen;
    private OverlayWindow? _bar, _patch;
    private IntPtr _thumbnail, _thumbnailOf;
    private DateTime _hideAt;
    private LoadingEnd _loading = new();
    private bool _canLook;
    private bool _inGame;
    private int _generation;

    public static bool IsNeeded(Settings s) => ModPresets.JoiningStyle(s) is not null || ModPresets.HasWideTopBar(s) || ModPresets.HasOldEscapeMenu(s);

    /// <param name="roblox">The game's window, or zero while there is none.</param>
    public GameOverlay(Settings settings, Func<IntPtr> roblox)
    {
        _roblox = roblox;
        _style = ModPresets.JoiningStyle(settings);
        _topBar = ModPresets.HasWideTopBar(settings);
        _oldMenu = ModPresets.HasOldEscapeMenu(settings);
        _unscaled = Flags.Is(settings.ActiveFastFlags, "DFFlagDisableDPIScale", "True");
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _timer.Tick += (_, _) => Step();
    }

    /// <summary>A game was started. The place is not always known yet.</summary>
    public void Start(long? place)
    {
        _inGame = false;
        CloseMenu();
        if (_style is null) return;
        CloseJoining();
        _loading = new();
        _screen = JoiningScreen.Create(_style);
        _joining = new OverlayWindow(_screen, seeThrough: false);
        _hideAt = DateTime.UtcNow + LongestWait;
        if (place is { } p) _ = ShowGameAsync(p, _generation);
        _timer.Start();
        Step();
    }

    /// <summary>The server is found and the game's data is on its way.</summary>
    public void Joining(long place)
    {
        if (_style is null) return;
        if (_joining is null) Start(null);
        _hideAt = DateTime.UtcNow + LongestJoin;
        _ = ShowGameAsync(place, _generation);
    }

    /// <summary>The game's data begins to arrive. Roblox's own screen stays for as long as that takes, so ours does too.</summary>
    public void Loaded()
    {
        _inGame = true;
        if (_joining is not null)
        {
            _loading.Arrived(DateTime.UtcNow);
            _hideAt = DateTime.UtcNow + LoadingEnd.Longest + Fade; // sooner once it is gone, see Step
            if (!(_canLook = _joining.KeepOutOfPictures())) Logger.Write("[WARN] The end of loading can't be seen, so it is guessed");
        }
        _timer.Start();
    }

    /// <summary>The player left, or the join failed.</summary>
    public void Stop()
    {
        _inGame = false;
        CloseJoining();
        CloseBar();
        CloseMenu();
        _timer.Stop();
    }

    public void Dispose() => Stop();

    private async Task ShowGameAsync(long place, int generation)
    {
        try
        {
            if (await RobloxApi.GetGameInfoAsync(place) is not { } game || generation != _generation) return;
            _screen?.SetGame(game.Name, game.Creator, null, null);
            var icon = RobloxApi.GetPictureAsync(game.IconUrl);
            var wide = await RobloxApi.GetPictureAsync(await RobloxApi.GetWidePictureAsync(game.UniverseId));
            var small = await icon;
            if (generation == _generation) _screen?.SetGame(game.Name, game.Creator, small, wide);
        }
        catch (Exception ex) { Logger.Write(ex, "The game could not be shown on the joining screen"); }
    }

    private void Step()
    {
        var roblox = _roblox();
        var now = DateTime.UtcNow;
        if (_joining is not null && now >= _hideAt) CloseJoining();
        if (_joining is not null) _joining.Alpha = Math.Clamp((_hideAt - now) / Fade, 0, 1);
        if (roblox == IntPtr.Zero || !IsWindowVisible(roblox) || IsIconic(roblox) || !GetClientRect(roblox, out var size) || size.Right < 200 || size.Bottom < 150)
        {
            _joining?.Away();
            _bar?.Away();
            _patch?.Away();
            MenuAway();
            return;
        }
        var corner = new Point();
        ClientToScreen(roblox, ref corner);
        _joining?.Follow(roblox, corner.X, corner.Y, size.Right, size.Bottom);
        // nothing can be seen while another window is in front, so it stays until the player is back
        if (_joining is not null && _loading.IsOver(now, () => !_canLook ? false : GetForegroundWindow() != roblox ? null : LoadingEnd.Look(corner.X, corner.Y, size.Right, size.Bottom))
            && now + Fade < _hideAt) _hideAt = now + Fade;
        StepMenu(roblox, corner, size, now);
        if (_topBar && _inGame && _joining is null) StepBar(roblox, corner, size.Right);
        else if (_bar is not null) { _bar.Away(); _patch!.Away(); }
        _timer.Interval = TimeSpan.FromMilliseconds(_joining is not null ? 33 : _menuOpen ? 50 : 100);
    }

    private void CloseJoining()
    {
        _generation++;
        _joining?.Close();
        _joining = null;
        _screen = null;
    }

    // --- the wide top bar ---

    /// <summary>Today's buttons, in Roblox's own pixels: a round one and a pill, from 12 to 56 below the top.</summary>
    private const int BarHeight = 36, ButtonsLeft = 12, ButtonsRight = 168, ButtonsBottom = 59;

    private void StepBar(IntPtr roblox, Point corner, int width)
    {
        if (_bar is null)
        {
            _patch = new OverlayWindow(new Border { Background = Look.Solid(EscapeMenuSkin.ShadeColour) }, seeThrough: false);
            _bar = new OverlayWindow(TopBarDrawing(), seeThrough: true);
        }
        double scale = Scale(roblox);
        int Px(double v) => (int)Math.Round(v * scale);
        // The strip right below today's buttons covers them, so it looks as if they weren't there. Windows draws it live, like a taskbar preview.
        _patch!.Follow(roblox, corner.X + Px(ButtonsLeft), corner.Y, Px(ButtonsRight - ButtonsLeft), Px(ButtonsBottom));
        if (_thumbnailOf != roblox)
        {
            if (_thumbnail != IntPtr.Zero) DwmUnregisterThumbnail(_thumbnail);
            _thumbnail = IntPtr.Zero;
            _thumbnailOf = roblox;
            if (DwmRegisterThumbnail(_patch.Handle, roblox, out _thumbnail) != 0) { _thumbnail = IntPtr.Zero; Logger.Write("[WARN] The top bar can't cover today's buttons"); }
        }
        if (_thumbnail == IntPtr.Zero) _patch.Away();
        else
        {
            var p = new Thumbnail
            {
                Flags = 1 | 2 | 4 | 8 | 16, Opacity = (byte)(_menuOpen ? 255 * (1 - EscapeMenuSkin.ShadeAlpha) : 255), // as dark as the rest behind the menu
                Visible = true, ClientOnly = true,
                To = new Rect { Right = Px(ButtonsRight - ButtonsLeft), Bottom = Px(ButtonsBottom) },
                From = new Rect { Left = Px(ButtonsLeft), Top = Px(ButtonsBottom), Right = Px(ButtonsRight), Bottom = Px(ButtonsBottom * 2) },
            };
            DwmUpdateThumbnailProperties(_thumbnail, ref p);
        }
        _bar.Follow(roblox, corner.X, corner.Y, width, Px(BarHeight));
    }

    /// <summary>How many pixels one of Roblox's is.</summary>
    private double Scale(IntPtr roblox) => _unscaled ? 1 : GetDpiForWindow(roblox) / 96.0;

    private void CloseBar()
    {
        if (_thumbnail != IntPtr.Zero) DwmUnregisterThumbnail(_thumbnail);
        _thumbnail = _thumbnailOf = IntPtr.Zero;
        _bar?.Close();
        _patch?.Close();
        _bar = _patch = null;
    }

    /// <summary>
    /// The bar of 2015 to 2019. The old pictures still come with Roblox. Each one is above the button of today that does the same,
    /// because the clicks go through: the menu, the list with the backpack in it, and the chat.
    /// </summary>
    public static FrameworkElement TopBarDrawing()
    {
        var icons = new Canvas { Width = 200, Height = BarHeight, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var (file, middle, width, height) in new[] { (@"Menu\Hamburger", 38, 28, 22), (@"Backpack\Backpack", 94, 20, 25), (@"Chat\Chat", 138, 25, 24) })
        {
            if (Icon(file) is not { } source) continue;
            var image = new Image { Source = source, Width = width, Height = height, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            Canvas.SetLeft(image, middle - width / 2.0);
            Canvas.SetTop(image, (BarHeight - height) / 2.0);
            icons.Children.Add(image);
        }
        // always 36 high inside, however large the window is in pixels
        return new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(102, 0, 0, 0)),
            Child = new Viewbox { Child = icons, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left },
        };
    }

    // --- the menu of 2015 ---

    private OverlayWindow? _shade, _menu;
    private EscapeMenuSkin? _skin;
    private DateTime _nextLook;
    private bool _menuOpen, _blind;

    /// <summary>
    /// Looks at a narrow strip of the game, five times a second, and only while the player is in a game that is in front.
    /// Nothing is drawn unless today's menu is found there.
    /// </summary>
    private void StepMenu(IntPtr roblox, Point corner, Rect size, DateTime now)
    {
        if (!_oldMenu || _blind) return;
        if (!_inGame || _joining is not null || GetForegroundWindow() != roblox) { MenuAway(); return; }
        if (!_menuOpen && now < _nextLook) return;
        _nextLook = now + TimeSpan.FromMilliseconds(180);
        double scale = Scale(roblox);
        if (RobloxMenu.Find(size.Right, size.Bottom, scale, (x, y, w, h) => ScreenPicture.Take(corner.X + x, corner.Y + y, w, h)) is not { } spot) { MenuAway(); return; }

        if (_menu is null)
        {
            _shade = new OverlayWindow(new Border { Background = Look.Solid(EscapeMenuSkin.ShadeColour) }, seeThrough: false) { Alpha = EscapeMenuSkin.ShadeAlpha };
            _menu = new OverlayWindow(_skin = new EscapeMenuSkin(Icon), seeThrough: true);
        }
        _skin!.Show(spot.Height / scale, spot.Tab, spot.Tabs);
        GetCursorPos(out var mouse);
        _skin.Point((mouse.X - corner.X - spot.Left) / scale, (mouse.Y - corner.Y - spot.Top) / scale);
        var (left, top, width, height) = spot.Pixels;
        // under the top bar, which stays as it is
        var above = _topBar ? _patch : null;
        _menu.Follow(roblox, corner.X + left, corner.Y + top, width, height, above);
        var holes = new List<(int, int, int, int)> { (left, top, width, height) };
        if (above is not null) holes.Add(((int)Math.Round(ButtonsLeft * scale), 0, (int)Math.Round((ButtonsRight - ButtonsLeft) * scale), (int)Math.Round(ButtonsBottom * scale)));
        _shade!.Follow(roblox, corner.X, corner.Y, size.Right, size.Bottom, above);
        _shade.Leave(size.Right, size.Bottom, holes);
        _menuOpen = true;
        if (_menu.KeepOutOfPictures() && _shade.KeepOutOfPictures()) return;
        // it would only see itself and stay for ever
        _blind = true;
        Logger.Write("[WARN] The old menu is off: this Windows can't take a picture without it");
        CloseMenu();
    }

    private void MenuAway()
    {
        _menuOpen = false;
        _menu?.Away();
        _shade?.Away();
    }

    private void CloseMenu()
    {
        _menuOpen = false;
        _menu?.Close();
        _shade?.Close();
        (_menu, _shade, _skin) = (null, null, null);
    }

    /// <summary>A picture from Roblox's textures\ui folder. Many old ones still come with it.</summary>
    public static ImageSource? Icon(string name)
    {
        foreach (var end in new[] { "@2x.png", ".png" })
            if (ModPresets.RobloxFile($@"content\textures\ui\{name}{end}") is { } file)
                try { return BitmapFrame.Create(new MemoryStream(File.ReadAllBytes(file)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); }
                catch (Exception ex) { Logger.Write(ex, "An old icon could not be read"); }
        return null;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Thumbnail
    {
        public int Flags; public Rect To, From; public byte Opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool Visible;
        [MarshalAs(UnmanagedType.Bool)] public bool ClientOnly;
    }
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out Rect rect);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h, ref Point point);
    [DllImport("user32.dll")] private static extern int GetDpiForWindow(IntPtr h);
    [DllImport("dwmapi.dll")] private static extern int DwmRegisterThumbnail(IntPtr to, IntPtr from, out IntPtr thumbnail);
    [DllImport("dwmapi.dll")] private static extern int DwmUnregisterThumbnail(IntPtr thumbnail);
    [DllImport("dwmapi.dll")] private static extern int DwmUpdateThumbnailProperties(IntPtr thumbnail, ref Thumbnail properties);
}

/// <summary>A window without frame that never takes the focus or a click, and stays right on top of another one.</summary>
internal sealed class OverlayWindow : Window
{
    private readonly bool _seeThrough;
    private (int X, int Y, int W, int H, bool Front) _at;
    private bool _shown;
    private double _alpha = 1;

    public IntPtr Handle { get; private set; }

    /// <param name="seeThrough">Transparent where nothing is drawn. Slower, so only for small ones.</param>
    public OverlayWindow(FrameworkElement content, bool seeThrough)
    {
        _seeThrough = seeThrough;
        ThemeMode = ThemeMode.None;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = ShowActivated = Focusable = IsHitTestVisible = false;
        AllowsTransparency = seeThrough;
        Background = seeThrough ? Brushes.Transparent : Brushes.Black;
        WindowStartupLocation = WindowStartupLocation.Manual;
        (Left, Top, Width, Height) = (-32000, -32000, 100, 100);
        Title = "Blimpstrap overlay";
        Content = content;
        SourceInitialized += (_, _) =>
        {
            Handle = new WindowInteropHelper(this).Handle;
            if (!_seeThrough) HwndSource.FromHwnd(Handle)!.AddHook(KeepLayered);
            const int transparent = 0x20, tool = 0x80, noActivate = 0x08000000;
            SetWindowLong(Handle, ExStyle, GetWindowLong(Handle, ExStyle) | transparent | tool | Layered | noActivate);
            ApplyAlpha();
        };
    }

    private const int ExStyle = -20, Layered = 0x80000;

    /// <summary>WPF takes this style away from a window that isn't see-through. Without it there is no fading, and clicks don't go through.</summary>
    private static IntPtr KeepLayered(IntPtr h, int message, IntPtr which, IntPtr styles, ref bool handled)
    {
        const int styleChanging = 0x7C;
        if (message != styleChanging || which.ToInt32() != ExStyle) return IntPtr.Zero;
        Marshal.WriteInt32(styles, 4, Marshal.ReadInt32(styles, 4) | Layered);
        handled = true; // before WPF's own code sees it
        return IntPtr.Zero;
    }

    public double Alpha
    {
        set
        {
            if (_seeThrough || value == _alpha) return;
            _alpha = value;
            ApplyAlpha();
        }
    }

    private void ApplyAlpha() { if (!_seeThrough && Handle != IntPtr.Zero) SetLayeredWindowAttributes(Handle, 0, (byte)Math.Round(_alpha * 255), 2); }

    public void Away()
    {
        if (!_shown) return;
        _shown = false;
        ShowWindow(Handle, 0);
    }

    /// <summary>What is behind this window can then be seen in a <see cref="ScreenPicture"/>. Screenshots and recordings by others don't show it either.</summary>
    public bool KeepOutOfPictures()
    {
        const int exclude = 0x11; // since Windows 10 2004
        return _keptOut || (_keptOut = Handle != IntPtr.Zero && SetWindowDisplayAffinity(Handle, exclude));
    }
    private bool _keptOut;

    /// <summary>Leaves these parts of the window out, from its corner.</summary>
    public void Leave(int w, int h, List<(int X, int Y, int W, int H)> holes)
    {
        var key = $"{w} {h} {string.Join(' ', holes)}";
        if (key == _holes) return;
        _holes = key;
        var region = CreateRectRgn(0, 0, w, h);
        foreach (var o in holes)
        {
            var hole = CreateRectRgn(o.X, o.Y, o.X + o.W, o.Y + o.H);
            CombineRgn(region, region, hole, 4 /* the first without the second */);
            DeleteObject(hole);
        }
        if (SetWindowRgn(Handle, region, true) == 0) DeleteObject(region); // otherwise it belongs to the window now
    }
    private string? _holes;

    /// <summary>Above everything while the other window is in front, and otherwise only just above that window.</summary>
    /// <param name="under">Goes right below this one instead of on top.</param>
    public void Follow(IntPtr other, int x, int y, int w, int h, OverlayWindow? under = null)
    {
        if (Handle == IntPtr.Zero) { Show(); ApplyAlpha(); }
        const int noActivate = 0x10, show = 0x40, noMove = 2, noSize = 1;
        bool front = GetForegroundWindow() == other;
        var at = (x, y, w, h, front);
        int flags = noActivate | show | (_shown && (_at.X, _at.Y, _at.W, _at.H) == (x, y, w, h) ? noMove | noSize : 0);
        if (front && under is { _shown: true }) SetWindowPos(Handle, under.Handle, x, y, w, h, flags);
        else if (front) SetWindowPos(Handle, -1 /* topmost */, x, y, w, h, flags);
        else if (!_shown || _at != at || !IsAbove(other))
        {
            SetWindowPos(Handle, -2 /* not topmost */, x, y, w, h, flags);
            var above = GetWindow(other, 3 /* the one before it */);
            if (above != Handle) SetWindowPos(Handle, above, 0, 0, 0, 0, noActivate | noMove | noSize);
        }
        (_at, _shown) = (at, true);
    }

    /// <summary>True when only other overlays are between this window and the one it belongs to.</summary>
    private bool IsAbove(IntPtr other)
    {
        var h = Handle;
        for (int i = 0; i < 3; i++)
            if ((h = GetWindow(h, 2 /* the next one below */)) == other) return true;
        return false;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong(IntPtr h, int index, int value);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr h, int key, byte alpha, int flags);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, int flags);
    [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr h, int affinity);
    [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr h, IntPtr region, bool redraw);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("gdi32.dll")] private static extern int CombineRgn(IntPtr to, IntPtr a, IntPtr b, int how);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr o);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int command);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, int which);
}
