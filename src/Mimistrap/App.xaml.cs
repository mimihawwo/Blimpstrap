using System.Windows;
using Mimistrap.Core;
using Mimistrap.Views;

namespace Mimistrap;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Logger.Init();
        Logger.Write($"Blimpstrap started, args: {e.Args.Length}");

        DispatcherUnhandledException += (_, ex) =>
        {
            Logger.Write(ex.Exception, "Unhandled");
            MessageBox.Show(ex.Exception.Message, "Blimpstrap", MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
        };

        var settings = Settings.Load();
        if (e.Args.FirstOrDefault() is not ("--screenshots" or "--game-pictures")) Installation.Locate(); // taking pictures must not touch the installation
        FocusOutline.Use();
        Ui.ApplyTheme(settings.Theme, settings.AppColours);
        History.Load(); // also deletes games older than five days

        var arg = e.Args.FirstOrDefault();
        if (arg is not null && (arg.StartsWith("roblox:", StringComparison.OrdinalIgnoreCase)
                             || arg.StartsWith("roblox-player:", StringComparison.OrdinalIgnoreCase)))
            _ = LaunchAsync(settings, arg, e.Args.ElementAtOrDefault(1) != SelfUpdate.SkipArgument);
        else if (arg == SelfUpdate.FinishArgument && e.Args.Length == 4 && int.TryParse(e.Args[2], out var old))
            _ = FinishUpdateAsync(settings, e.Args[1], old, e.Args[3]);
        else if (arg == "--install-only")
            _ = InstallOnlyAsync(settings);
        else if (arg is "-player" or "--player")
            _ = LaunchAsync(settings, null, e.Args.ElementAtOrDefault(1) != SelfUpdate.SkipArgument);
        else if (arg == "--screenshots" && e.Args.Length > 1)
            _ = ScreenshotsAsync(e.Args[1], e.Args.ElementAtOrDefault(2) ?? "Dark");
        else if (arg == "--game-pictures" && e.Args.Length > 1)
            _ = Views.Screenshots.GamePicturesAsync(e.Args[1], e.Args[2..]).ContinueWith(t =>
            {
                if (t.Exception is { } x) Logger.Write(x, "Pictures failed");
                Dispatcher.Invoke(Shutdown);
            });
        else if (arg == "--uninstall")
        {
            Ui.InFront(new UninstallWindow()).ShowDialog();
            Shutdown();
        }
        else
        {
            if (Installation.OlderInstalled() is { } older)
            {
                var update = Ui.InFront(new UpdateWindow(older));
                update.ShowDialog();
                if (update.Updated) { System.Diagnostics.Process.Start(Paths.InstalledExe, "--updated").Dispose(); Shutdown(); return; }
                if (!update.GoOn) { Shutdown(); return; }
            }
            else Installation.RefreshSameVersion();
            if (!TermsWindow.Ask(settings)) { Shutdown(); return; }
            if (!settings.SetupDone || arg == "--setup")
            {
                var setup = Ui.InFront(new SetupWindow(settings) { OpenSettings = () => new MainWindow(settings, fromSetup: true) });
                setup.ShowDialog();
                if (setup.Play) _ = LaunchAsync(settings, null);
                else if (!setup.Finished) Shutdown(); // closed halfway: nothing was changed, and it asks again next time
                return;
            }
            if (arg is null) // from a shortcut without anything else, like the one in the Start menu
            {
                var start = Ui.InFront(new StartWindow(settings, () => new MainWindow(settings, fromStart: true)));
                start.ShowDialog();
                if (start.Play) _ = LaunchAsync(settings, null);
                else if (!start.WentOn) Shutdown();
                return;
            }
            // naming a page skips the opening scene
            Ui.InFront(new MainWindow(settings, arg == "--page" ? e.Args.ElementAtOrDefault(1) : null, updated: arg == "--updated")).Show();
        }
    }

    /// <summary>Between the old and the new version: the same launch window stays on the screen.</summary>
    private async Task FinishUpdateAsync(Settings settings, string tag, int oldProcess, string launch)
    {
        var loader = Ui.InFront(Loaders.LoaderCatalog.Create(settings));
        loader.SetStatus($"Updating Blimpstrap to {tag.TrimStart('v')}...");
        loader.SetProgress(null);
        loader.Show();
        try { await Task.Run(() => SelfUpdate.FinishAsync(tag, oldProcess, launch)); }
        catch (Exception ex) { Logger.Write(ex, "Roblox could not be started after the update"); Ui.Warn($"Blimpstrap was updated, but Roblox could not be started:\n\n{ex.Message}"); }
        loader.CloseLoader();
        Shutdown();
    }

    private async Task LaunchAsync(Settings settings, string? uri, bool update = true)
    {
        try { await new LaunchController(settings, uri, update).RunAsync(); }
        catch (Exception ex) { Logger.Write(ex, "Launch controller failed"); }
        Shutdown();
    }

    private async Task ScreenshotsAsync(string folder, string theme)
    {
        int code = 0;
        try { await Screenshots.RunAsync(folder, theme); }
        catch (Exception ex) { Logger.Write(ex, "Screenshots failed"); code = 1; }
        Environment.Exit(code);
    }

    /// <summary>Headless install/update, used for testing. Exit code 0 on success.</summary>
    private async Task InstallOnlyAsync(Settings settings)
    {
        try
        {
            await new Launcher(settings).PrepareAsync(CancellationToken.None, allowFallback: false);
            Logger.Write("Install-only finished");
            Shutdown(0);
        }
        catch (Exception ex)
        {
            Logger.Write(ex, "Install-only failed");
            Shutdown(1);
        }
    }
}
