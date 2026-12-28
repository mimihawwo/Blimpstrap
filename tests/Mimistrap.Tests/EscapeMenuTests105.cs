using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Mimistrap.Core;
using Mimistrap.Views;
using Mimistrap.Views.Pages;

namespace Mimistrap.Tests;

/// <summary>What the overlays recognise on the screen. The pictures are made here, with the sizes from Roblox's own scripts.</summary>
public class EscapeMenuTests105
{
    /// <summary>A game window with the menu in it, unless there are no tabs.</summary>
    private sealed class Game
    {
        public readonly int Width, Height;
        public readonly double Scale, MenuTop, MenuHeight;
        private readonly int[] _pixels;

        public Game(int width, int height, double scale = 1, int tabs = 5, int tab = 0, double topStrip = 58, Func<int, int, int>? behind = null)
        {
            (Width, Height, Scale, _pixels) = (width, height, scale, new int[width * height]);
            behind ??= (x, y) => 0x204060 + (x * 7 + y * 13) % 90 * 0x010101;
            for (int i = 0; i < _pixels.Length; i++) _pixels[i] = behind(i % width, i / width);
            MenuHeight = RobloxMenu.HeightIn(height / scale, topStrip);
            MenuTop = height / scale / 2 + 10 - MenuHeight / 2;
            if (tabs == 0) return;
            Fill(0, 0, 840, MenuHeight, c => (c >> 16) * 3 / 10 << 16 | (c >> 8 & 255) * 3 / 10 << 8 | (c & 255) * 3 / 10);
            for (int i = 0; i < tabs; i++) Fill(20 + i * 800.0 / tabs + 50, 22, 60, 16, _ => 0xD0D0D0); // the names
            Fill(20 + tab * 800.0 / tabs + 3, 58, 800.0 / tabs - 2, 2, _ => 0xFFFFFF);
        }

        /// <summary>In Roblox's units, from the corner of the menu.</summary>
        public Game Fill(double x, double y, double w, double h, Func<int, int> colour)
        {
            double left = (Width / Scale - 840) / 2;
            int Px(double v) => (int)Math.Round(v * Scale);
            for (int py = Math.Max(0, Px(MenuTop + y)); py < Math.Min(Height, Px(MenuTop + y + h)); py++)
                for (int px = Px(left + x); px < Px(left + x + w); px++) _pixels[py * Width + px] = colour(_pixels[py * Width + px]);
            return this;
        }

        public MenuSpot? Find() => RobloxMenu.Find(Width, Height, Scale, Cut);
        private ScreenPicture Cut(int x, int y, int w, int h) => new(w, h, Enumerable.Range(0, w * h).Select(i => _pixels[(y + i / w) * Width + x + i % w]).ToArray());
    }

    [Theory]
    [InlineData(1920, 1080, 1.0, 5, 0, 58)]
    [InlineData(1920, 1080, 1.0, 5, 4, 36)]
    [InlineData(1920, 1080, 1.0, 4, 2, 58)]
    [InlineData(1920, 1017, 1.0, 5, 1, 58)] // in a window with a title bar
    [InlineData(1280, 720, 1.0, 5, 1, 58)]
    [InlineData(1280, 720, 1.0, 4, 0, 36)]
    [InlineData(1000, 560, 1.0, 5, 3, 58)]
    [InlineData(1920, 1080, 1.25, 5, 2, 58)]
    [InlineData(2560, 1440, 1.5, 4, 3, 36)]
    [InlineData(3840, 2160, 2.0, 5, 0, 58)]
    public void The_menu_and_its_open_tab_are_found(int w, int h, double scale, int tabs, int tab, double strip)
    {
        var game = new Game(w, h, scale, tabs, tab, strip);
        var spot = Assert.NotNull(game.Find());
        Assert.Equal((tab, tabs), (spot.Tab, spot.Tabs));
        Assert.InRange(spot.Left - (w - 840 * scale) / 2, -1, 1);
        Assert.InRange(spot.Top - game.MenuTop * scale, -1.6, 1.6);
        Assert.InRange(spot.Height - game.MenuHeight * scale, -3.2, 3.2);
    }

    [Fact]
    public void Nothing_is_drawn_unless_it_is_exactly_that_menu()
    {
        Assert.Null(new Game(1920, 1080, tabs: 0).Find()); // closed
        Assert.Null(new Game(1920, 1080, tabs: 0, behind: (_, _) => 0xFFFFFF).Find()); // a white game
        Assert.Null(new Game(1920, 1080, tabs: 0, behind: (_, _) => 0).Find()); // a black one
        Assert.Null(new Game(1920, 1080, tabs: 3).Find()); // tabs nobody knows
        Assert.Null(new Game(1080, 1920).Find()); // upright windows have another layout
        Assert.Null(new Game(800, 600, tabs: 0).Find()); // and small ones
        Assert.Null(new Game(1920, 1080).Fill(0, 0, 840, 734, c => (c & 0xFEFEFE) >> 1).Find()); // a question in front makes it darker
        Assert.Null(new Game(1920, 1080).Fill(23, 58, 158, 2, _ => 0x303030).Find()); // Leave and Reset have no tabs
        Assert.Null(new Game(1920, 1080).Fill(503, 58, 158, 2, _ => 0xFFFFFF).Find()); // two open tabs
        Assert.Null(new Game(1920, 1080, tabs: 0, behind: (_, _) => 0xB0B0B0).Fill(23, 58, 158, 2, _ => 0xFFFFFF).Find()); // a line in a bright game
        // a menu of the right width that is somewhere else
        Assert.Null(new Game(1920, 1080, tabs: 0, behind: (_, _) => 0x101010).Fill(23, 98, 158, 2, _ => 0xFFFFFF).Find());
    }

    [Fact]
    public void The_mouse_pointer_and_snow_behind_the_menu_do_not_matter()
    {
        Assert.Equal(1, new Game(1920, 1080, tab: 1).Fill(240, 45, 14, 22, _ => 0x101010).Find()?.Tab);
        Assert.Equal(1, new Game(1920, 1080, tab: 1).Fill(400, 45, 3, 22, _ => 0xFFFFFF).Find()?.Tab);
        Assert.Equal(3, new Game(1920, 1080, tab: 3, behind: (_, _) => 0xFFFFFF).Find()?.Tab);
    }

    [Fact]
    public void The_drawing_has_todays_order_because_the_clicks_go_through()
    {
        OnUiThread(() =>
        {
            var skin = new EscapeMenuSkin(_ => null);
            string Names() => string.Join(", ", ((Canvas)skin.Child).Children.OfType<TextBlock>().Select(t => t.Text));
            skin.Show(734, 0, 5);
            Assert.Equal("Players, Settings, Record, Report, Help, Leave Game, Reset Character, Resume Game", Names());
            skin.Show(734, 3, 4);
            Assert.Equal("Players, Settings, Report, Help, Leave Game, Reset Character, Resume Game", Names());

            Color Button(int i) => ((SolidColorBrush)((Canvas)skin.Child).Children.OfType<Border>().Where(b => b.Height == 60).ElementAt(i + 1).Background).Color;
            var normal = Button(1);
            skin.Point(420, 690);
            Assert.Equal((normal, normal), (Button(0), Button(2)));
            Assert.NotEqual(normal, Button(1));
            skin.Point(420, 400);
            Assert.Equal(normal, Button(1));
            skin.Show(734, 0, 5, canReset: false);
            skin.Point(420, 690);
            Assert.Equal(normal, Button(1));
            Assert.True(skin.Hides(420, 30) && skin.Hides(420, 690) && skin.Hides(-5, 300)); // where the pointer is drawn again
            Assert.False(skin.Hides(420, 300));
        });
    }

    [Fact]
    public void The_drawn_menu_is_no_file_and_needs_the_overlay()
    {
        var s = new Settings();
        Assert.False(GameOverlay.IsNeeded(s));
        ModPresets.Set(s.Mods, ModPresets.EscapeMenu, "2015");
        Assert.True(ModPresets.HasOldEscapeMenu(s));
        Assert.True(GameOverlay.IsNeeded(s) && SessionWatcher.IsNeeded(s));
        Assert.Empty(ModPresets.Files(s.Mods, [], _ => []));
        Assert.NotNull(Pictures.Embedded("esc-2015"));
        s.Mods.Presets[ModPresets.EscapeMenu] = "1999"; // from a newer or damaged file
        Assert.False(GameOverlay.IsNeeded(s));
    }

    private static ScreenPicture Screen(Func<double, double, int> colour) =>
        new(48, 27, Enumerable.Range(0, 48 * 27).Select(i => colour((i % 48 + 0.5) / 48, (i / 48 + 0.5) / 27)).ToArray());

    [Fact]
    public void Robloxs_loading_screen_is_told_from_a_game()
    {
        // the picture and name in the middle, the text and the moving line at the bottom
        static int Loading(double x, double y) => x is > 0.44 and < 0.56 && y is > 0.35 and < 0.61 ? 0xA06040 : y > 0.95 ? 0xC0C0C0 : 0x080808;
        Assert.True(LoadingEnd.IsLoadingScreen(Screen(Loading)));
        Assert.True(LoadingEnd.IsLoadingScreen(Screen((x, y) => x is > 0.8 and < 0.82 && y is > 0.5 and < 0.55 ? 0xFFFFFF : Loading(x, y)))); // the mouse pointer
        Assert.True(LoadingEnd.IsLoadingScreen(Screen((x, y) => x is > 0.44 and < 0.56 && y is > 0.35 and < 0.61 ? 0xA06040 : 0x09090B))); // 2026 loading screen
        Assert.True(LoadingEnd.IsLoadingScreen(Screen((x, y) => x is > 0.44 and < 0.56 && y is > 0.35 and < 0.61 ? 0xA06040 : 0x111015))); // nudged slightly brighter/tinted by ReShade
        Assert.False(LoadingEnd.IsLoadingScreen(Screen((x, y) => 0x181818 + (int)(x * 40) * 0x010101)));
        Assert.False(LoadingEnd.IsLoadingScreen(Screen((_, _) => 0))); // a game that fades in from black
        Assert.False(LoadingEnd.IsLoadingScreen(Screen((_, _) => 0x030303))); // fade-to-black in game
        Assert.False(LoadingEnd.IsLoadingScreen(Screen((_, _) => 0x2D2D2D))); // our own
        Assert.False(LoadingEnd.IsLoadingScreen(Screen((x, y) => x > 0.75 ? 0x204060 : Loading(x, y)))); // half gone
    }

    /// <summary>Seconds after the data began to arrive, until the end is noticed. Looks 30 times a second.</summary>
    private static double Ends(Func<double, bool?> look, bool arrivesAgain = false)
    {
        var start = new DateTime(2026, 12, 27, 23, 11, 52, DateTimeKind.Utc);
        var end = new LoadingEnd();
        Assert.False(end.IsOver(start, () => false)); // not before the log says so
        end.Arrived(start);
        for (int i = 0; ; i++)
        {
            double t = i / 30.0;
            if (arrivesAgain) end.Arrived(start.AddSeconds(t));
            if (end.IsOver(start.AddSeconds(t), () => look(t))) return t;
        }
    }

    [Fact]
    public void Our_joining_screen_stays_until_robloxs_is_gone_but_never_for_ever()
    {
        Assert.InRange(Ends(t => t < 3.4), 3.4, 3.7);
        Assert.InRange(Ends(_ => false), 0.9, 1.1); // no loading screen at all, or it can't be seen
        Assert.InRange(Ends(t => t < 5 && !(t is > 2 and < 2.05)), 5, 5.3); // one odd picture
        Assert.InRange(Ends(t => t < 4 ? null : false), 4, 4.3); // another window was in front
        Assert.InRange(Ends(_ => true), 29.9, 30.1);
        Assert.InRange(Ends(_ => null, arrivesAgain: true), 29.9, 30.1);
    }

    /// <summary>Every 1296 pixels are one picture of a real join (0.05 s apart), from the moment our screen used to go away. The game is there after 0.85 s.</summary>
    [Fact]
    public void A_recorded_join_is_covered_until_the_game_is_there()
    {
        var frames = Read("join-recording.png").Pixels.Chunk(48 * 27).Select(p => new ScreenPicture(48, 27, p)).ToList();
        Assert.Equal(29, frames.Count);
        Assert.Equal(17, frames.TakeWhile(LoadingEnd.IsLoadingScreen).Count());
        Assert.DoesNotContain(frames.Skip(17), LoadingEnd.IsLoadingScreen);
        Assert.InRange(Ends(t => LoadingEnd.IsLoadingScreen(frames[Math.Clamp((int)((t - 1.2) / 0.05), 0, 28)])), 2.05, 2.25);
    }

    private static ScreenPicture Read(string name)
    {
        var file = new FormatConvertedBitmap(BitmapFrame.Create(new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, name))), PixelFormats.Bgr32, null, 0);
        var pixels = new int[file.PixelWidth * file.PixelHeight];
        file.CopyPixels(pixels, file.PixelWidth * 4, 0);
        return new(file.PixelWidth, file.PixelHeight, pixels.Select(p => p & 0xFFFFFF).ToArray());
    }

    /// <summary>From a screenshot of client 0.751 at 1920 x 1080. The panel really was at 540, 183 and 840 x 734 large. Another window lies over its right part.</summary>
    [Fact]
    public void The_menu_is_found_in_a_real_screenshot()
    {
        var spot = Assert.NotNull(RobloxMenu.Find(1920, 1080, 1, (x, y, w, h) => { Assert.Equal((540, 220, 840, 28), (x, y, w, h)); return Read("real-menu-tabs.png"); }));
        Assert.Equal((540, 183, 840, 734), spot.Pixels);
        Assert.Equal((1, 5), (spot.Tab, spot.Tabs));
    }

    [Fact]
    public void The_menu_is_found_when_reshade_dims_and_tints_the_tab_line()
    {
        var game = new Game(1920, 1080, 1, tabs: 5, tab: 1, topStrip: 58);
        // Simulate RoShade Depth Glossy: white underline dimmed to ~rgb(233,229,228) with softened edges
        game.Fill(20 + 160 + 3, 58, 158, 2, _ => 0xE9E5E4);
        game.Fill(20 + 160 + 3, 58, 8, 2, _ => 0xA39B98);
        game.Fill(20 + 160 + 3 + 152, 58, 6, 2, _ => 0x8A8380);
        var spot = Assert.NotNull(game.Find());
        Assert.Equal((1, 5), (spot.Tab, spot.Tabs));
        Assert.Equal((540, 183, 840, 734), spot.Pixels);
    }

    [Fact]
    public void Reset_looks_turned_off_when_the_game_turned_it_off()
    {
        static ScreenPicture Button(int letters) => new(100, 24, Enumerable.Range(0, 2400).Select(i => i % 9 == 0 ? letters : 0x302E31).ToArray());
        var spot = new MenuSpot(540, 183, 840, 734, 0, 5);
        Assert.True(RobloxMenu.CanReset(spot, 1, (_, _, _, _) => Button(0xF7F7F8)));
        Assert.False(RobloxMenu.CanReset(spot, 1, (_, _, _, _) => Button(0x8F8E90)));
        Assert.True(RobloxMenu.CanReset(spot, 1, (_, _, _, _) => null));
        RobloxMenu.CanReset(spot, 1, (x, y, w, h) => { Assert.True(x > 829 && x + w < 1091 && y >= 849 && y + h <= 897); return null; });
    }

    /// <summary>From a screenshot of the broken question. Its upper part, a picture with games, is left out.</summary>
    private static ScreenPicture Question(Action<int[]>? change = null)
    {
        var lower = Read("real-question.png");
        change?.Invoke(lower.Pixels);
        return lower;
    }

    [Fact]
    public void The_closing_question_gets_names_only_while_they_are_broken()
    {
        static void Letters(int[] p, int x, int colour) { for (int y = 142; y < 156; y++) for (int i = 0; i < 90; i += 3) p[y * 540 + x + i] = colour; }
        Assert.True(ClosingQuestion.IsThere(Question(), 1));
        Assert.False(ClosingQuestion.IsThere(Question(p => { Letters(p, 100, 0xF7F7F8); Letters(p, 350, 0x272930); }), 1)); // once Roblox has fixed it
        Assert.False(ClosingQuestion.IsThere(Question(p => Letters(p, 350, 0x272930)), 1));
        Assert.False(ClosingQuestion.IsThere(Question(p => Array.Fill(p, 0x272930)), 1)); // a panel without buttons
        Assert.False(ClosingQuestion.IsThere(Question(p => Array.Fill(p, 0xF7F7F8)), 1));
        Assert.False(ClosingQuestion.IsThere(new(100, 100, new int[10000]), 1));
        var s = new Settings();
        EnginePresets.All.Single(p => p.Id == "old-menu").Set(s.FastFlags, 1);
        Assert.True(GameOverlay.IsNeeded(s)); // only with the side menu
        EnginePresets.All.Single(p => p.Id == "old-menu").Set(s.FastFlags, 2);
        Assert.False(GameOverlay.IsNeeded(s));
    }

    /// <summary>A small window at the very back for a moment, with a white one of ours over it.</summary>
    [Fact]
    public void A_capture_shows_the_window_and_not_what_lies_on_it() => OnUiThread(() =>
    {
        static void Wait(int ms)
        {
            var frame = new DispatcherFrame();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (_, _) => { t.Stop(); frame.Continue = false; };
            t.Start();
            Dispatcher.PushFrame(frame);
        }
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, int flags);
        static Window Show(Brush colour)
        {
            var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Left = 0, Top = 0, Width = 240, Height = 160, Background = colour };
            w.Show();
            SetWindowPos(new WindowInteropHelper(w).Handle, 1 /* behind all others */, 0, 0, 0, 0, 0x13);
            return w;
        }
        var cover = Show(Brushes.White);
        var game = Show(Brushes.Red);
        try
        {
            Wait(200);
            using var capture = WindowCapture.Start(new WindowInteropHelper(game).Handle, TimeSpan.FromMilliseconds(20));
            if (capture is null) return; // no graphics card or an old Windows. The game's overlay then draws nothing
            for (int i = 0; i < 50 && !capture.Next(); i++) Wait(20);
            Assert.All(capture.Read(20, 20, 60, 30)!.Pixels, p => Assert.Equal(0xFF0000, p));
            Assert.All(capture.Spread(200, 100, 6, 4)!.Pixels, p => Assert.Equal(0xFF0000, p));
            Assert.Null(capture.Read(0, 0, 5000, 10)); // outside
            Assert.False(capture.WindowChanged());
            game.Width += 60;
            for (int i = 0; i < 50 && !capture.WindowChanged(); i++) { Wait(20); capture.Next(); }
            Assert.True(capture.WindowChanged());
            game.Close();
            Wait(50);
            capture.Refresh(); // a window that is gone is not an error
        }
        finally { game.Close(); cover.Close(); }
    });

    private static void OnUiThread(Action test)
    {
        ExceptionDispatchInfo? failed = null;
        var thread = new Thread(() => { try { test(); } catch (Exception ex) { failed = ExceptionDispatchInfo.Capture(ex); } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failed?.Throw();
    }
}
