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
/// Old parts of Roblox that are no longer in it, drawn in ordinary windows on top of the game: the joining screens, the wide top bar,
/// the menu of 2015, and the two broken buttons of a question Roblox asks with the menu of 2020.
/// Clicks go through to Roblox. Nothing in Roblox is changed or read, except its log, the place of its window and what the screen shows there.
/// </summary>
public sealed class GameOverlay : IDisposable
{
    private static readonly TimeSpan Fade = TimeSpan.FromSeconds(0.3);
    /// <summary>A message like "this game is full" must never stay hidden behind the drawing.</summary>
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(12), LongestJoin = TimeSpan.FromSeconds(25);

    private readonly Func<IntPtr> _roblox;
    private readonly string? _style;
    private readonly bool _topBar, _oldMenu, _sideMenu, _unscaled;
    private readonly DispatcherTimer _timer;
    private OverlayWindow? _joining;
    private JoiningScreen? _screen;
    private OverlayWindow? _bar;
    private DateTime _hideAt;
    private LoadingEnd _loading = new();
    private bool? _stillLoading;
    private string _loadingInfo = "";
    private bool _fadeLogged;
    private readonly Func<IntPtr, bool> _inFront;
    private readonly Func<int, int, int, int, ScreenPicture?> _look;
    private bool _inGame;
    private int _generation;

    public static bool IsNeeded(Settings s) => ModPresets.JoiningStyle(s) is not null || ModPresets.HasWideTopBar(s) || ModPresets.HasOldEscapeMenu(s) || HasSideMenu(s);

    /// <summary>The menu of 2020, option 1 of "old-menu".</summary>
    private static bool HasSideMenu(Settings s) => EnginePresets.All.First(p => p.Id == "old-menu").Current(s.ActiveFastFlags) == 1;

    /// <param name="roblox">The game's window, or zero while there is none.</param>
    /// <param name="inFront">This and the next one are only for trying it out on a window that stays behind the others.</param>
    public GameOverlay(Settings settings, Func<IntPtr> roblox, Func<IntPtr, bool>? inFront = null, Func<int, int, int, int, ScreenPicture?>? screen = null)
    {
        _roblox = roblox;
        _inFront = inFront ?? (h => GetForegroundWindow() == h);
        _look = screen ?? ScreenPicture.Take;
        _style = ModPresets.JoiningStyle(settings);
        _topBar = ModPresets.HasWideTopBar(settings);
        _oldMenu = ModPresets.HasOldEscapeMenu(settings);
        _sideMenu = HasSideMenu(settings);
        _unscaled = Flags.Is(settings.ActiveFastFlags, "DFFlagDisableDPIScale", "True");
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _timer.Tick += (_, _) => Step();
        _pointerTimer.Tick += (_, _) => StepPointer();
    }

    /// <summary>A game was started. The place is not always known yet.</summary>
    public void Start(long? place)
    {
        _inGame = false;
        CloseMenu();
        CloseQuestion();
        BarAway();
        if (_style is null) return;
        CloseJoining();
        _loading = new();
        _stillLoading = null;
        _loadingInfo = "";
        _fadeLogged = false;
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
        CloseQuestion();
        ClosePointer();
        StopCapture();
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
            BarAway();
            MenuAway();
            QuestionAway();
            StopCapture();
            return;
        }
        var corner = new Point();
        ClientToScreen(roblox, ref corner);
        _joining?.Follow(roblox, corner.X, corner.Y, size.Right, size.Bottom);
        bool picture = NewPicture(roblox, now);
        if (_joining is not null)
        {
            if (picture && _capture!.Spread(size.Right, size.Bottom, LoadingEnd.Columns, LoadingEnd.Rows) is { } p)
                (_stillLoading, _loadingInfo) = LoadingEnd.Check(p);
            // without a capture the end is guessed. While another window is in front it stays until the player is back
            if (_loading.IsOver(now, () => { var seen = _stillLoading; _stillLoading = null; return _blind ? false : seen; }) && now + Fade < _hideAt)
            {
                _hideAt = now + Fade;
                if (!_fadeLogged)
                {
                    _fadeLogged = true;
                    Logger.Write($"Joining screen ending ({(_blind ? "capture unavailable" : string.IsNullOrEmpty(_loadingInfo) ? "timeout" : _loadingInfo)})");
                }
            }
        }
        StepMenu(roblox, corner, size, now, picture);
        StepQuestion(roblox, corner, size, now, picture);
        StepBar(roblox, corner, size, now);
        _timer.Interval = TimeSpan.FromMilliseconds(_refreshed ? 20 : _joining is not null ? 33 : _capture is not null ? 50 : 100);
    }

    private void CloseJoining()
    {
        _generation++;
        _joining?.Close();
        _joining = null;
        _screen = null;
    }

    // --- the game without our drawings on it ---

    private WindowCapture? _capture;
    private IntPtr _captureOf;
    private DateTime _nextPicture, _lastPicture;
    private bool _refreshed, _blind;
    private int _silent;

    /// <summary>
    /// Captures the window only while something of ours covers a place that has to be seen, and it is in front. Nothing covers it before,
    /// so then <see cref="ScreenPicture.Take"/> is enough. True when there is a new picture in <see cref="_capture"/>.
    /// </summary>
    private bool NewPicture(IntPtr roblox, DateTime now)
    {
        bool waitingToJoin = _joining is not null && _loading.Began;
        if (_blind || !waitingToJoin && !_inFront(roblox) || !(_menuFound || _questionFound || waitingToJoin)) { StopCapture(); return false; }
        if (_capture is not null && (_captureOf != roblox || _capture.WindowChanged()))
        {
            StopCapture(); // another size: everything is somewhere else now, so look again from the start
            MenuAway();
            QuestionAway();
            return false;
        }
        if (_capture is null)
        {
            if ((_capture = WindowCapture.Start(roblox, TimeSpan.FromMilliseconds(40))) is null) { GiveUp(); return false; }
            (_captureOf, _lastPicture, _refreshed) = (roblox, now, true);
            return false;
        }
        if (!_refreshed)
        {
            if (now < _nextPicture) return false;
            _capture.Refresh();
            _refreshed = true;
            return false;
        }
        if (_capture.Next())
        {
            (_refreshed, _lastPicture, _nextPicture) = (false, now, now + TimeSpan.FromMilliseconds(75));
            return true;
        }
        if (now - _lastPicture < TimeSpan.FromSeconds(1.5)) return false;
        // a game draws all the time, so something is wrong. Never leave a drawing on it that nobody watches
        StopCapture();
        MenuAway();
        QuestionAway();
        if (++_silent >= 2) GiveUp();
        return false;
    }

    private void GiveUp()
    {
        _blind = true;
        Logger.Write("[WARN] The game can't be captured, so nothing is drawn over its menus and the end of loading is guessed");
        CloseMenu();
        CloseQuestion();
    }

    private void StopCapture()
    {
        _capture?.Dispose();
        _capture = null;
        _refreshed = false;
    }

    // --- the wide top bar ---

    private int _barSeen;
    private (int Width, bool Chat)? _barShape;
    private DateTime _nextBarLook;

    /// <summary>
    /// Only while Roblox's own bar is there, which is looked at a few times a second. The strip leaves that place free, so the screen shows it. Two looks in a row must see it before the strip
    /// appears, and one that doesn't takes it away. While another window is in front it is gone.
    /// </summary>
    private void StepBar(IntPtr roblox, Point corner, Rect size, DateTime now)
    {
        if (!_topBar || !_inGame || _joining is not null || _menuFound || !_inFront(roblox)) { BarAway(); return; }
        if (now < _nextBarLook) return;
        _nextBarLook = now + TimeSpan.FromMilliseconds(_barSeen > 0 ? 90 : 180);
        double scale = Scale(roblox);
        int Px(double v) => (int)Math.Round(v * scale);
        if (_look(corner.X + Px(WideTopBar.LookX), corner.Y + Px(WideTopBar.LookY), Px(WideTopBar.LookWidth), Px(WideTopBar.LookHeight)) is not { } p
            || !WideTopBar.IsThere(p, scale, _barSeen >= 2)) { BarAway(); return; }
        bool chat = WideTopBar.HasChat(p, scale, _barSeen >= 2 && _barShape is { Chat: false });
        if (++_barSeen < 2) return;

        _bar ??= new OverlayWindow(new Border(), seeThrough: true);
        var shape = (size.Right, chat);
        if (_barShape != shape) _bar.Content = WideTopBar.Strip(size.Right / scale, shape.Item2);
        _barShape = shape;
        _bar.Follow(roblox, corner.X, corner.Y, size.Right, Px(WideTopBar.Height));
    }

    private void BarAway()
    {
        _barSeen = 0;
        _bar?.Away();
    }

    private void CloseBar()
    {
        _barSeen = 0;
        _barShape = null;
        _bar?.Close();
        _bar = null;
    }

    /// <summary>How many pixels one of Roblox's is.</summary>
    private double Scale(IntPtr roblox) => _unscaled ? 1 : GetDpiForWindow(roblox) / 96.0;

    // --- the menu of 2015 ---

    private OverlayWindow? _shade, _menu;
    private EscapeMenuSkin? _skin;
    private DateTime _nextLook;
    private DateTime _nextResetLook;
    private (double X, double Y, double Scale) _menuAt;
    /// <summary>Roblox's menu is there, and ours is drawn over it. The first time the capture has to see it too.</summary>
    private bool _menuFound, _menuOpen, _captureAgrees, _canReset = true;
    private int _menuMisses, _menuHideLogs;

    /// <summary>
    /// Looks at a narrow strip of the game, five times a second, and only while the player is in a game that is in front.
    /// Nothing is drawn unless today's menu is found there.
    /// </summary>
    private void StepMenu(IntPtr roblox, Point corner, Rect size, DateTime now, bool picture)
    {
        if (!_oldMenu || _blind) return;
        if (!_inGame) { MenuAway("not-in-game"); return; }
        if (_joining is not null) { MenuAway("joining"); return; }
        if (!_inFront(roblox)) { MenuAway("not-in-front"); return; }
        double scale = Scale(roblox);
        bool viaCapture = _menuFound;
        Func<int, int, int, int, ScreenPicture?> look;
        if (viaCapture)
        {
            if (!picture) return;
            look = _capture!.Read;
        }
        else
        {
            if (now < _nextLook) return;
            _nextLook = now + TimeSpan.FromMilliseconds(180);
            look = (x, y, w, h) => _look(corner.X + x, corner.Y + y, w, h);
        }
        if (RobloxMenu.Find(size.Right, size.Bottom, scale, look) is not { } spot)
        {
            if (_menuOpen && ++_menuMisses < 2) return;
            MenuAway(viaCapture ? "capture-no-match" : "screen-no-match");
            return;
        }
        _menuMisses = 0;
        _captureAgrees |= _menuFound;
        _menuFound = true;
        if (!_captureAgrees) return;

        if (_menu is null)
        {
            _shade = new OverlayWindow(new Border { Background = Look.Solid(EscapeMenuSkin.ShadeColour) }, seeThrough: false) { Alpha = EscapeMenuSkin.ShadeAlpha };
            _menu = new OverlayWindow(_skin = new EscapeMenuSkin(Icon), seeThrough: true);
            Logger.Write($"Escape menu overlay shown ({spot.Tabs} tabs, active={spot.Tab}, size={spot.Width:0}x{spot.Height:0})");
        }
        if (now >= _nextResetLook)
        {
            _nextResetLook = now + TimeSpan.FromSeconds(0.5);
            _canReset = RobloxMenu.CanReset(spot, scale, look);
        }
        _skin!.Show(spot.Height / scale, spot.Tab, spot.Tabs, _canReset);
        _menuAt = (corner.X + spot.Left, corner.Y + spot.Top, scale);
        var (left, top, width, height) = spot.Pixels;
        _menu.Follow(roblox, corner.X + left, corner.Y + top, width, height);
        _shade!.Follow(roblox, corner.X, corner.Y, size.Right, size.Bottom);
        _shade.Leave(size.Right, size.Bottom, (left, top, width, height));
        _menuOpen = true;
        ShowPointer();
    }

    private void MenuAway(string reason = "")
    {
        if (_menuOpen && _menuHideLogs < 5 && !string.IsNullOrEmpty(reason))
        {
            _menuHideLogs++;
            Logger.Write($"Escape menu overlay hidden ({reason})");
        }
        if (_menuFound) _nextLook = DateTime.UtcNow + TimeSpan.FromMilliseconds(180); // ours may still be on the screen for a moment
        _menuFound = _menuOpen = false;
        _menuMisses = 0;
        _nextResetLook = default;
        _menu?.Away();
        _shade?.Away();
    }

    private void CloseMenu()
    {
        _menuFound = _menuOpen = false;
        _menu?.Close();
        _shade?.Close();
        (_menu, _shade, _skin) = (null, null, null);
    }

    // --- the broken buttons of the closing question ---

    private OverlayWindow? _question;
    private DateTime _nextQuestionLook;
    private bool _questionFound, _asking;
    private (int X, int Y, int W, int H) _questionAt;

    private void StepQuestion(IntPtr roblox, Point corner, Rect size, DateTime now, bool picture)
    {
        if (!_sideMenu || _blind) return;
        if (!_inGame || _joining is not null || !_inFront(roblox)) { QuestionAway(); return; }
        if (_questionFound ? !picture : now < _nextQuestionLook) return;
        _nextQuestionLook = now + TimeSpan.FromMilliseconds(280);
        double scale = Scale(roblox);
        int Px(double v) => (int)Math.Round(v * scale);
        int left = (size.Right - Px(ClosingQuestion.PanelWidth)) / 2, top = (size.Bottom - Px(ClosingQuestion.PanelHeight)) / 2;
        int lower = top + Px(ClosingQuestion.PictureHeight), width = Px(ClosingQuestion.PanelWidth), height = Px(ClosingQuestion.PanelHeight - ClosingQuestion.PictureHeight);
        var p = left < 0 || top < 0 ? null : _questionFound ? _capture!.Read(left, lower, width, height) : _look(corner.X + left, corner.Y + lower, width, height);
        if (p is null || !ClosingQuestion.IsThere(p, scale)) { QuestionAway(); return; }
        _captureAgrees |= _questionFound;
        _questionFound = true;
        if (!_captureAgrees) return;
        _question ??= new OverlayWindow(ClosingQuestion.Buttons(), seeThrough: false);
        _questionAt = (corner.X + left, corner.Y + top + Px(ClosingQuestion.Top), Px(ClosingQuestion.PanelWidth), Px(ClosingQuestion.Height));
        _question.Follow(roblox, _questionAt.X, _questionAt.Y, _questionAt.W, _questionAt.H);
        _asking = true;
        ShowPointer();
    }

    private void QuestionAway()
    {
        if (_questionFound) _nextQuestionLook = DateTime.UtcNow + TimeSpan.FromMilliseconds(280); // ours may still be on the screen for a moment
        _questionFound = _asking = false;
        _question?.Away();
    }

    private void CloseQuestion()
    {
        _questionFound = _asking = false;
        _question?.Close();
        _question = null;
    }

    // --- the mouse pointer ---

    /// <summary>Roblox draws its pointer into the game, so it disappears behind our solid parts. There, and only there, it is drawn again.</summary>
    private const int PointerSize = 64;
    private readonly DispatcherTimer _pointerTimer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
    private OverlayWindow? _pointer;
    private (Point, Rect, (double, double, double), bool, bool) _pointerFor;

    private void ShowPointer() { if (!_pointerTimer.IsEnabled) _pointerTimer.Start(); }

    private void StepPointer()
    {
        var roblox = _roblox();
        if (!_menuOpen && !_asking || roblox == IntPtr.Zero || !_inFront(roblox) || !GetCursorPos(out var mouse)) { _pointer?.Away(); _pointerTimer.Stop(); _pointerFor = default; return; }
        GetClientRect(roblox, out var size);
        var now = (mouse, size, _menuAt, _menuOpen, _asking);
        if (now.Equals(_pointerFor)) return; // the mouse lies still
        _pointerFor = now;
        double scale = Scale(roblox);
        bool hidden = _asking && mouse.X >= _questionAt.X && mouse.X < _questionAt.X + _questionAt.W && mouse.Y >= _questionAt.Y && mouse.Y < _questionAt.Y + _questionAt.H;
        if (_menuOpen)
        {
            double x = (mouse.X - _menuAt.X) / _menuAt.Scale, y = (mouse.Y - _menuAt.Y) / _menuAt.Scale;
            _skin!.Point(x, y);
            hidden = _skin.Hides(x, y);
        }
        var corner = new Point();
        ClientToScreen(roblox, ref corner);
        hidden &= mouse.X >= corner.X && mouse.Y >= corner.Y && mouse.X < corner.X + size.Right && mouse.Y < corner.Y + size.Bottom; // Windows shows its own outside
        _pointerTimer.Interval = TimeSpan.FromMilliseconds(hidden ? 15 : 45); // it only has to move smoothly where it is ours
        if (!hidden) { _pointer?.Away(); return; }
        if (_pointer is null)
        {
            ImageSource? arrow = null;
            if (ModPresets.RobloxFile(@"content\textures\Cursors\KeyboardMouse\ArrowCursor.png", asInGame: true) is { } file)
                try { arrow = BitmapFrame.Create(new MemoryStream(File.ReadAllBytes(file)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); }
                catch (Exception ex) { Logger.Write(ex, "The mouse pointer could not be read"); }
            _pointer = new OverlayWindow(new Image { Source = arrow, Stretch = Stretch.Uniform }, seeThrough: true);
        }
        int full = (int)Math.Round(PointerSize * scale); // its middle is the point that clicks
        _pointer.Follow(roblox, mouse.X - full / 2, mouse.Y - full / 2, full, full);
    }

    private void ClosePointer()
    {
        _pointerTimer.Stop();
        _pointerFor = default;
        _pointer?.Close();
        _pointer = null;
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
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out Rect rect);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h, ref Point point);
    [DllImport("user32.dll")] private static extern int GetDpiForWindow(IntPtr h);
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

    /// <summary>Leaves this part of the window out, from its corner.</summary>
    public void Leave(int w, int h, (int X, int Y, int W, int H) part)
    {
        if (_left == (w, h, part)) return;
        _left = (w, h, part);
        var region = CreateRectRgn(0, 0, w, h);
        var hole = CreateRectRgn(part.X, part.Y, part.X + part.W, part.Y + part.H);
        CombineRgn(region, region, hole, 4 /* the first without the second */);
        DeleteObject(hole);
        if (SetWindowRgn(Handle, region, true) == 0) DeleteObject(region); // otherwise it belongs to the window now
    }
    private (int, int, (int, int, int, int)) _left;

    /// <summary>Above everything while the other window is in front, and otherwise only just above that window.</summary>
    public void Follow(IntPtr other, int x, int y, int w, int h)
    {
        if (Handle == IntPtr.Zero) { Show(); ApplyAlpha(); }
        const int noActivate = 0x10, show = 0x40, noMove = 2, noSize = 1;
        bool front = GetForegroundWindow() == other;
        var at = (x, y, w, h, front);
        int flags = noActivate | show | (_shown && (_at.X, _at.Y, _at.W, _at.H) == (x, y, w, h) ? noMove | noSize : _shown && (_at.W, _at.H) == (w, h) ? noSize : 0);
        if (_shown && _at == at && front) return; // asking for the top again and again makes it flash
        if (front) SetWindowPos(Handle, -1 /* topmost */, x, y, w, h, flags);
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
    [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr h, IntPtr region, bool redraw);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("gdi32.dll")] private static extern int CombineRgn(IntPtr to, IntPtr a, IntPtr b, int how);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr o);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int command);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, int which);
}
