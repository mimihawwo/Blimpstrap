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
        Ui.ApplyTheme(settings.Theme);
        History.Load(); // also deletes games older than five days

        var arg = e.Args.FirstOrDefault();
        if (arg is not null && (arg.StartsWith("roblox:", StringComparison.OrdinalIgnoreCase)
                             || arg.StartsWith("roblox-player:", StringComparison.OrdinalIgnoreCase)))
            _ = LaunchAsync(settings, arg);
        else if (arg == "--install-only")
            _ = InstallOnlyAsync(settings);
        else if (arg is "-player" or "--player")
            _ = LaunchAsync(settings, null);
        else if (arg == "--screenshots" && e.Args.Length > 1)
            _ = ScreenshotsAsync(e.Args[1], e.Args.ElementAtOrDefault(2) ?? "Dark");
        else if (arg == "--uninstall")
        {
            new UninstallWindow().ShowDialog();
            Shutdown();
        }
        else
        {
            Installation.UpdateIfNewer();
            Views.OpeningScene.FollowsTime = settings.SkyFollowsTime;
            bool setup = !settings.SetupDone || arg == "--setup";
            if (setup) new SetupWindow(settings) { AskFirst = () => TermsWindow.Ask(settings) }.ShowDialog();
            // closing the setup before its question is not a yes
            if (setup ? !settings.TermsAccepted : !TermsWindow.Ask(settings)) { Shutdown(); return; }
            // the setup already had an opening scene; naming a page skips the one of the settings window
            new MainWindow(settings, setup ? "Integrations" : arg == "--page" ? e.Args.ElementAtOrDefault(1) : null).Show();
        }
    }

    private async Task LaunchAsync(Settings settings, string? uri)
    {
        try { await new LaunchController(settings, uri).RunAsync(); }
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
