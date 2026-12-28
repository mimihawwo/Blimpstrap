using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Mimistrap.Core;
using Mimistrap.Loaders;

namespace Mimistrap.Views;

/// <summary>
/// Test tool: "Blimpstrap.exe --screenshots folder [Light|Dark]" renders every page and launch window to PNG.
/// Uses default settings in memory and saves nothing else.
/// </summary>
public static class Screenshots
{
    /// <summary>Pages skip their online checks while this is on.</summary>
    public static bool Active { get; private set; }

    public static async Task RunAsync(string folder, string theme)
    {
        Active = true;
        Directory.CreateDirectory(folder);
        Ui.ApplyTheme(theme);
        var sample = new Settings { Theme = theme, Programs = { new Companion { Path = Paths.Executable } } };
        FlagImport.Read("""{"DFIntDebugFRMQualityLevelOverride":"21","FFlagPlayerListReskin4":"False","FFlagExampleAddedByHand":"1"}""", sample.FastFlags).ApplyTo(sample.FastFlags);
        var main = new MainWindow(sample, null) { ShowActivated = false };
        Away(main).Show();
        await Settle(300);
        File.WriteAllText(Path.Combine(folder, "frame.txt"), Chrome.Report(main));
        foreach (var name in main.PageNames)
        {
            main.GoToPage(name);
            await Settle(400);
            Save((FrameworkElement)main.Content, Path.Combine(folder, $"page-{name}.png"), theme);
            // the whole page, also what is below the fold
            if (main.CurrentBody is { } body) Save(body, Path.Combine(folder, $"full-{name}.png"), theme);
            foreach (var row in main.RowsOf(name))
                if (row.Control is Pages.PreviewPicker picker && (row.Title is "Colours" or "Mouse cursor" or "Emoji" || row.Section == "Old menus")) Save(picker.Laid(), Path.Combine(folder, $"pick-{row.Title}.png"), theme);
        }
        // the search, and the folded row it leads to
        main.SearchBox.Text = "leaderboard";
        await Settle(300);
        Save((FrameworkElement)main.Content, Path.Combine(folder, "search.png"), theme);
        var folded = main.RowsOf("Mods").First(r => r.Title == "Leaderboard");
        main.GoTo(folded);
        await Settle(600);
        Save((FrameworkElement)main.Content, Path.Combine(folder, "page-Mods-open.png"), theme);
        Save(main.CurrentBody!, Path.Combine(folder, "full-Mods-open.png"), theme);
        // one era, for somebody who has Fleasion on
        var (flags, presets) = (sample.FastFlags.DeepClone().AsObject(), new Dictionary<string, string>(sample.Mods.Presets));
        (sample.FleasionMode, sample.FleasionAccepted) = ("Auto", true);
        OldMenus.Apply(sample, OldMenus.Eras.First(e => e.Id == "2018"));
        folded.Page.OnShown();
        main.GoTo(folded.Page.Rows.First(r => r.Section == "Old menus"));
        await Settle(1800);
        Save((FrameworkElement)main.Content, Path.Combine(folder, "page-Mods-era.png"), theme);
        Save(main.CurrentBody!, Path.Combine(folder, "full-Mods-era.png"), theme);
        (sample.FastFlags, sample.Mods.Presets, sample.FleasionMode, sample.FleasionAccepted) = (flags, presets, "Off", false);
        folded.Page.OnShown();
        (main.Width, main.Height) = (main.MinWidth, 770);
        folded.Page.ScrollTo(folded.Page.Rows.First(r => r.Section == "Old menus"));
        await Settle(600);
        Save((FrameworkElement)main.Content, Path.Combine(folder, "page-Mods-narrow.png"), theme);
        (main.Width, main.Height) = (1080, 770);
        foreach (var scale in new[] { 1, 1.25, 1.5 }) Sliders(Path.Combine(folder, $"sliders-{scale * 100}.png"), scale);
        main.GoToPage("Settings");
        main.ShowUpdate(new ToolRelease("v9.9.9", "", "", 0));
        main.ShowLinks(@"C:\Games\Oldstrap.exe");
        await Settle(300);
        Save((FrameworkElement)main.Content, Path.Combine(folder, "page-update.png"), theme);
        var terms = TermsWindow.Sample();
        Away(terms).Show();
        await Settle(400);
        Save((FrameworkElement)terms.Content, Path.Combine(folder, "terms.png"), theme);
        File.AppendAllText(Path.Combine(folder, "frame.txt"), Chrome.Report(terms));
        terms.Hide();
        var fleasion = FleasionWarning.Sample();
        Away(fleasion).Show();
        await Settle(400);
        Save((FrameworkElement)fleasion.Content, Path.Combine(folder, "fleasion-warning.png"), theme);
        fleasion.Hide();
        var uninstall = new UninstallWindow { ShowActivated = false };
        Away(uninstall).Show();
        await Settle(300);
        Save((FrameworkElement)uninstall.Content, Path.Combine(folder, "uninstall.png"), theme);
        uninstall.Hide();
        var update = new UpdateWindow(new Version(0, 9, 1)) { ShowActivated = false };
        Away(update).Show();
        await Settle(300);
        Save((FrameworkElement)update.Content, Path.Combine(folder, "update.png"), theme);
        update.Hide();
        var start = new StartWindow(sample, () => new Window()) { ShowActivated = false };
        Away(start).Show();
        await Settle(400);
        Save((FrameworkElement)start.Content, Path.Combine(folder, "start.png"), "Dark");
        start.Hide();
        foreach (var (w, h) in new[] { (1080.0, 770.0), (1920.0, 1032.0) }) // the normal window, and a full screen
        {
            var ground = new System.Windows.Controls.Grid { Width = w, Height = h };
            var opening = new Window { Content = ground, SizeToContent = SizeToContent.WidthAndHeight, Width = 1080, Height = 770, ShowActivated = false };
            OpeningScene.Play(ground, opening, "dusk");
            Away(opening).Show();
            await Settle(350);
            Save(ground, Path.Combine(folder, $"opening-{w}-a.png"), "Dark");
            await Settle(900);
            Save(ground, Path.Combine(folder, $"opening-{w}-b.png"), "Dark");
            opening.Hide();
        }
        var setup = new SetupWindow(new Settings()) { ShowActivated = false };
        Away(setup).Show();
        for (int i = 0; i < setup.PageCount; i++)
        {
            setup.Go(i);
            await Settle(900);
            Save((FrameworkElement)setup.Content, Path.Combine(folder, $"setup-{i}.png"), "Dark");
        }
        setup.Hide();
        var turning = new System.Windows.Controls.Canvas { Width = 300 * 9, Height = 230, Background = Look.Solid(0x6A2A80) };
        for (int i = 0; i < 9; i++)
        {
            var ship = new Airship(240, Look.Solid(0xD63A86));
            ship.Pose(i * Math.PI / 4, 0.03);
            System.Windows.Controls.Canvas.SetLeft(ship, 30 + i * 300);
            System.Windows.Controls.Canvas.SetTop(ship, 40);
            turning.Children.Add(ship);
        }
        var stage = Away(new Window { Content = turning, SizeToContent = SizeToContent.WidthAndHeight });
        stage.Show();
        await Settle(300);
        Save(turning, Path.Combine(folder, "turning.png"), "Dark");
        stage.Hide();
        // the blimp's way without progress, one picture for each eighth of its circle
        var loop = new System.Windows.Controls.Canvas { Width = 640 * 4, Height = 360 * 2 };
        for (int i = 0; i < 8; i++)
        {
            var sky = new Sky(640, 360, "dusk", 210);
            sky.Blimp.Margin = new Thickness(0, 0, 0, 70);
            var flight = new SkyFlight();
            for (int step = 0; step < i * SkyFlight.Period / 8 * 100; step++) flight.Step(0.01);
            (sky.Away, sky.Far, sky.Heading, sky.Power) = ((flight.Place - 0.5) * 520, flight.Far, flight.Heading, flight.Power);
            (sky.Width, sky.Height) = (640, 360);
            sky.Pose();
            var bar = new System.Windows.Shapes.Rectangle { Width = Math.Max(0, Math.Min(1, flight.Right) - Math.Max(0, flight.Left)) * 520, Height = 8, Fill = Brushes.White };
            System.Windows.Controls.Canvas.SetLeft(sky, i % 4 * 640);
            System.Windows.Controls.Canvas.SetTop(sky, i / 4 * 360);
            System.Windows.Controls.Canvas.SetLeft(bar, i % 4 * 640 + 60 + Math.Max(0, flight.Left) * 520);
            System.Windows.Controls.Canvas.SetTop(bar, i / 4 * 360 + 292);
            loop.Children.Add(sky);
            loop.Children.Add(bar);
        }
        var round = Away(new Window { Content = loop, SizeToContent = SizeToContent.WidthAndHeight });
        round.Show();
        await Settle(300);
        Save(loop, Path.Combine(folder, "circle.png"), "Dark");
        round.Hide();
        foreach (var style in LoaderCatalog.All)
        {
            var w = style.Create(LoaderOptions.From(new Settings { LoaderShowBuild = true }));
            w.ShowActivated = false;
            w.SetStatus("Installing Roblox...");
            w.SetProgress(0.4); w.SetBuild("production", "version-c1f9d027352b4852"); // the longest it can be
            Away(w).Show();
            await Settle(500);
            Save((FrameworkElement)w.Content, Path.Combine(folder, $"loader-{style.Id}.png"), "Light");
            w.CloseLoader();
        }
    }

    /// <summary>"--game-pictures folder [icon wide name creator]": the drawings that go over the game. Also makes the previews for the Mods page.</summary>
    public static async Task GamePicturesAsync(string folder, string[] game)
    {
        Active = true;
        Directory.CreateDirectory(folder);
        static ImageSource Read(string file) => BitmapFrame.Create(new Uri(Path.GetFullPath(file)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        async Task Shoot(FrameworkElement e, double w, double h, string name)
        {
            (e.Width, e.Height) = (w, h);
            var ground = new System.Windows.Controls.Grid { Children = { e }, Width = w, Height = h };
            var window = Away(new Window { Content = ground, SizeToContent = SizeToContent.WidthAndHeight, WindowStyle = WindowStyle.None });
            window.Show();
            await Settle(400);
            Save(ground, Path.Combine(folder, name + ".png"), "Dark");
            window.Close();
        }
        foreach (var (style, w, h) in new[] { ("2017", 1080.0, 628.0), ("2018", 1651.0, 884.0), ("2022", 1503.0, 760.0), ("2017", 1280.0, 720.0), ("2018", 1280.0, 720.0), ("2022", 1280.0, 720.0), ("2018", 1920.0, 1080.0) })
        {
            var screen = JoiningScreen.Create(style);
            if (game.Length == 4) screen.SetGame(game[2], game[3], Read(game[0]), Read(game[1]));
            else
            {
                var sky = new Sky(768, 432, "day", 420) { Width = 768, Height = 432 };
                await Shoot(sky, 768, 432, "sample");
                screen.SetGame("Blimp Simulator", "Blimpstrap", new BitmapImage(new Uri("pack://application:,,,/Blimpstrap;component/Assets/logo.png")), Read(Path.Combine(folder, "sample.png")));
            }
            await Shoot(screen, w, h, $"joining-{style}-{w}");
        }
        // real screenshots in the folder, with the drawings where they would be in the game
        foreach (var name in new[] { "real-menu", "real-question" })
        {
            if (!File.Exists(Path.Combine(folder, name + ".png"))) continue;
            var picture = new FormatConvertedBitmap((BitmapSource)Read(Path.Combine(folder, name + ".png")), PixelFormats.Bgr32, null, 0);
            int w = picture.PixelWidth, h = picture.PixelHeight, left = (w - 540) / 2, top = (h - 392) / 2;
            var pixels = new int[w * h];
            picture.CopyPixels(pixels, w * 4, 0);
            ScreenPicture Cut(int x, int y, int cw, int ch) => new(cw, ch, Enumerable.Range(0, cw * ch).Select(i => pixels[(y + i / cw) * w + x + i % cw] & 0xFFFFFF).ToArray());
            var scene = new System.Windows.Controls.Grid { Background = new ImageBrush(picture) };
            if (RobloxMenu.Find(w, h, 1, Cut) is { } spot) Cover(scene, spot, w, h, RobloxMenu.CanReset(spot, 1, Cut));
            else if (ClosingQuestion.IsThere(Cut(left, top + 200, 540, 192), 1))
            {
                var buttons = ClosingQuestion.Buttons();
                (buttons.Width, buttons.Height, buttons.Margin) = (540, ClosingQuestion.Height, new Thickness(left, top + ClosingQuestion.Top, 0, 0));
                (buttons.HorizontalAlignment, buttons.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
                scene.Children.Add(buttons);
            }
            else Logger.Write($"[WARN] {name}: nothing was found");
            await Shoot(scene, w, h, name + "-drawn");
        }
        static void Cover(System.Windows.Controls.Grid scene, MenuSpot spot, int w, int h, bool canReset)
        {
            var at = spot.Pixels;
            var skin = new EscapeMenuSkin(GameOverlay.Icon) { Width = at.Width, Height = at.Height, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(at.Left, at.Top, 0, 0) };
            skin.Show(spot.Height, spot.Tab, spot.Tabs, canReset);
            scene.Children.Add(new System.Windows.Shapes.Path
            {
                Fill = Look.Solid(EscapeMenuSkin.ShadeColour), Opacity = EscapeMenuSkin.ShadeAlpha,
                Data = Geometry.Combine(new RectangleGeometry(new Rect(0, 0, w, h)), new RectangleGeometry(new Rect(at.Left, at.Top, at.Width, at.Height)), GeometryCombineMode.Exclude, null),
            });
            scene.Children.Add(skin);
        }
        var bar = new System.Windows.Controls.Grid { Background = new ImageBrush(Pictures("sky-ft")) { Stretch = Stretch.UniformToFill } };
        // two and a half times as large as in a game
        bar.Children.Add(new System.Windows.Controls.Viewbox { Child = new System.Windows.Controls.Grid { Width = 224, Height = 36, Children = { WideTopBar.Strip(224, true), OldButtons() } }, Height = 90, VerticalAlignment = VerticalAlignment.Top });
        await Shoot(bar, 560, 315, "topbar-2015");

        // the old menu, placed by the same code that finds today's menu in a game. "background.png" in the folder can be a screenshot
        var behind = Path.Combine(folder, "background.png");
        foreach (var (w, h, tab, tabs, page) in new[] { (1920, 1080, 1, 5, 600.0), (1920, 1080, 0, 4, 600.0), (1280, 720, 0, 5, RobloxMenu.HeightIn(720, 58) - 134) })
        {
            System.Windows.Controls.Grid Scene() => new()
            {
                Background = new ImageBrush(File.Exists(behind) ? Read(behind) : Pictures("sky-ft")) { Stretch = Stretch.UniformToFill },
                Children = { TodaysMenu(page, tab, tabs) },
            };
            var name = $"escape-{w}-{tab}";
            await Shoot(Scene(), w, h, name + "-today");
            var picture = new FormatConvertedBitmap((BitmapSource)Read(Path.Combine(folder, name + "-today.png")), PixelFormats.Bgr32, null, 0);
            var pixels = new int[w * h];
            picture.CopyPixels(pixels, w * 4, 0);
            var found = RobloxMenu.Find(w, h, 1, (x, y, cw, ch) => new(cw, ch, Enumerable.Range(0, cw * ch).Select(i => pixels[(y + i / cw) * w + x + i % cw] & 0xFFFFFF).ToArray()));
            if (found is not { } spot) { Logger.Write($"[WARN] {name}: the menu was not found"); continue; }
            var scene = Scene();
            Cover(scene, spot, w, h, canReset: true);
            await Shoot(scene, w, h, name + "-2015");
        }
        static ImageSource? Pictures(string name) => Pages.Pictures.Embedded(name);
    }

    /// <summary>What Roblox draws in its bar of 2020 once the logo is replaced. Only for pictures.</summary>
    private static FrameworkElement OldButtons()
    {
        var c = new System.Windows.Controls.Canvas();
        if (ModPresets.RobloxFile(@"content\textures\ui\Menu\Hamburger@2x.png") is { } file)
        {
            var lines = new System.Windows.Controls.Image { Width = 24, Height = 24, Source = BitmapFrame.Create(new MemoryStream(WideTopBar.LinesInsteadOfLogo(File.ReadAllBytes(file), 3))) };
            System.Windows.Controls.Canvas.SetLeft(lines, 20);
            System.Windows.Controls.Canvas.SetTop(lines, 8);
            c.Children.Add(lines);
        }
        c.Children.Add(new System.Windows.Shapes.Path { Fill = Brushes.White, Data = Geometry.Parse("F0 M66.5,10 H86.5 L88,11.5 V24.5 L86.5,26 H82 L76.5,31 L71,26 H66.5 L65,24.5 V11.5 Z M72,16 H81 V18 H72 Z M73.5,19 H79 V20.7 H73.5 Z") });
        return c;
    }

    /// <summary>Roblox's centre menu as its scripts lay it out, see <see cref="RobloxMenu"/>. Only for pictures.</summary>
    private static FrameworkElement TodaysMenu(double page, int tab, int tabs)
    {
        static System.Windows.Controls.TextBlock Text(string text, double size, double opacity = 1) => new()
            { Text = text, FontSize = size, Opacity = opacity, Foreground = Brushes.White, FontFamily = new FontFamily(new Uri("pack://application:,,,/Blimpstrap;component/Assets/Loading/"), "./#Montserrat"), FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
        var c = new System.Windows.Controls.Canvas { Width = RobloxMenu.PanelWidth, Height = page + 2 * RobloxMenu.Row + RobloxMenu.Below };
        void Add(FrameworkElement e, double x, double y) { System.Windows.Controls.Canvas.SetLeft(e, x); System.Windows.Controls.Canvas.SetTop(e, y); c.Children.Add(e); }
        var names = tabs == 5 ? new[] { "People", "Settings", "Captures", "Report", "Help" } : ["People", "Settings", "Report", "Help"];
        for (int i = 0; i < tabs; i++) Add(Text(names[i], 17.5, i == tab ? 1 : 0.5), 20 + i * 800 / tabs + 55, 18);
        Add(new System.Windows.Controls.Border { Width = 800 / tabs - 2, Height = 2, Background = Brushes.White }, 20 + tab * 800 / tabs + 3, 58);
        for (int i = 0; i < (int)((page - 16) / 56); i++)
        {
            Add(new System.Windows.Controls.Border { Width = 777, Height = 48, CornerRadius = new(8), Background = new SolidColorBrush(Color.FromArgb(60, 57, 59, 61)) }, 32, 76 + i * 56);
            Add(Text(new[] { "Shift Lock Switch", "Camera Mode", "Camera Sensitivity", "Movement Mode", "Volume", "Full Screen", "Graphics Mode", "Graphics Quality", "Performance Stats", "Micro Profiler" }[i % 10], 16), 48, 90 + i * 56);
            Add(Text(new[] { "Off", "Default (Classic)", "0.5", "Default (Keyboard)", "10", "On", "Manual", "10", "Off", "Off" }[i % 10], 15, 0.8), 600, 90 + i * 56);
        }
        var keys = new[] { "L    Leave", "R    Respawn", "ESC    Resume" };
        for (int i = 0; i < 3; i++)
            Add(new System.Windows.Controls.Border { Width = 784 / 3.0, Height = 48, CornerRadius = new(8), Background = new SolidColorBrush(Color.FromArgb(36, 255, 255, 255)), Child = new System.Windows.Controls.Grid { Children = { Text(keys[i], 17) }, HorizontalAlignment = HorizontalAlignment.Center } }, 20 + i * (784 / 3.0 + 8), page + 66);
        return new System.Windows.Controls.Border { Background = new SolidColorBrush(Color.FromArgb(179, 0, 0, 0)), CornerRadius = new(10), Child = c, Margin = new Thickness(0, 20, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    }

    /// <summary>The slider at several values, laid out like on a screen with this scaling.</summary>
    private static void Sliders(string file, double scale)
    {
        var column = new System.Windows.Controls.StackPanel { Width = 400, UseLayoutRounding = true };
        column.SetResourceReference(System.Windows.Controls.Panel.BackgroundProperty, "SkyBrush");
        foreach (var value in new[] { 0, 1, 2, 7, 10, 15, 20, 21 })
        {
            var line = Ui.Across(Ui.SliderValue(value == 0 ? "Chosen in Roblox" : $"{value}"), new System.Windows.Controls.Slider { Width = 200, Maximum = 21, Value = value });
            line.Margin = new Thickness(16, 5, 16, 5);
            column.Children.Add(line);
        }
        VisualTreeHelper.SetRootDpi(column, new DpiScale(scale, scale));
        column.Measure(new Size(400, double.PositiveInfinity));
        column.Arrange(new Rect(column.DesiredSize));
        column.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(column.ActualWidth * scale), (int)Math.Ceiling(column.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bmp.Render(column);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(file);
        enc.Save(fs);
    }

    /// <summary>Far outside every screen and not in the taskbar, so nobody at the PC is disturbed.</summary>
    private static T Away<T>(T w) where T : Window
    {
        (w.WindowStartupLocation, w.Left, w.Top, w.ShowInTaskbar, w.ShowActivated) = (WindowStartupLocation.Manual, -20000, -20000, false, false);
        return w;
    }

    private static async Task Settle(int ms)
    {
        await Task.Delay(ms);
        await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    }

    public static void Save(FrameworkElement e, string file, string theme)
    {
        var rect = new Rect(0, 0, Math.Max(1, e.ActualWidth), Math.Max(1, e.ActualHeight));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(theme == "Light" ? Color.FromRgb(243, 243, 243) : Color.FromRgb(32, 32, 32)), null, rect);
            dc.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None }, null, rect);
        }
        var bmp = new RenderTargetBitmap((int)rect.Width, (int)rect.Height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(file);
        enc.Save(fs);
    }
}
