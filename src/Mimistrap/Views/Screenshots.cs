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
        foreach (var name in main.PageNames)
        {
            main.GoToPage(name);
            await Settle(400);
            Save((FrameworkElement)main.Content, Path.Combine(folder, $"page-{name}.png"), theme);
            // the whole page, also what is below the fold
            if (main.CurrentBody is { } body) Save(body, Path.Combine(folder, $"full-{name}.png"), theme);
        }
        var terms = TermsWindow.Sample();
        Away(terms).Show();
        await Settle(400);
        Save((FrameworkElement)terms.Content, Path.Combine(folder, "terms.png"), theme);
        terms.Hide();
        var uninstall = new UninstallWindow { ShowActivated = false };
        Away(uninstall).Show();
        await Settle(300);
        Save((FrameworkElement)uninstall.Content, Path.Combine(folder, "uninstall.png"), theme);
        uninstall.Hide();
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
            ship.Pose(1 - i / 4.0, 0.03);
            System.Windows.Controls.Canvas.SetLeft(ship, 30 + i * 300);
            System.Windows.Controls.Canvas.SetTop(ship, 40);
            turning.Children.Add(ship);
        }
        var stage = Away(new Window { Content = turning, SizeToContent = SizeToContent.WidthAndHeight });
        stage.Show();
        await Settle(300);
        Save(turning, Path.Combine(folder, "turning.png"), "Dark");
        stage.Hide();
        foreach (var style in LoaderCatalog.All)
        {
            var w = style.Create(LoaderOptions.From(new Settings { LoaderShowBuild = true }));
            w.ShowActivated = false;
            w.SetStatus("Installing Roblox...");
            w.SetProgress(0.4); w.SetBuild("production", "0.700.0.7000000");
            Away(w).Show();
            await Settle(500);
            Save((FrameworkElement)w.Content, Path.Combine(folder, $"loader-{style.Id}.png"), "Light");
            w.CloseLoader();
        }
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
