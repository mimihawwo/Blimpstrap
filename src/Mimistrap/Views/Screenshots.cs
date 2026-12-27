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
                if (row.Control is Pages.PreviewPicker picker && (row.Title is "Colours" or "Mouse cursor" or "Emoji")) Save(picker.Laid(), Path.Combine(folder, $"pick-{row.Title}.png"), theme);
        }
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
        foreach (var (style, w, h) in new[] { ("2017", 1080.0, 628.0), ("2018", 1651.0, 884.0), ("2022", 1503.0, 760.0), ("2017", 1280.0, 720.0), ("2018", 1280.0, 720.0), ("2022", 1280.0, 720.0) })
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
        var bar = new System.Windows.Controls.Grid { Background = new ImageBrush(Pictures("sky-ft")) { Stretch = Stretch.UniformToFill } };
        bar.Children.Add(new System.Windows.Controls.Border { Child = GameOverlay.TopBarDrawing(), Height = 90, VerticalAlignment = VerticalAlignment.Top });
        await Shoot(bar, 560, 315, "topbar-2015");
        static ImageSource? Pictures(string name) => Pages.Pictures.Embedded(name);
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
