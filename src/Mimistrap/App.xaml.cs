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
        Logger.Write($"Mimistrap started, args: {e.Args.Length}");

        DispatcherUnhandledException += (_, ex) =>
        {
            Logger.Write(ex.Exception, "Unhandled");
            MessageBox.Show(ex.Exception.Message, "Mimistrap", MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
        };

        var arg = e.Args.FirstOrDefault();
        if (arg is not null && (arg.StartsWith("roblox:", StringComparison.OrdinalIgnoreCase)
                             || arg.StartsWith("roblox-player:", StringComparison.OrdinalIgnoreCase)))
            new LaunchWindow(arg).Show();
        else if (arg == "--install-only")
            _ = InstallOnlyAsync();
        else if (arg is "-player" or "--player")
            new LaunchWindow(null).Show();
        else
            new MainWindow().Show();
    }

    /// <summary>Headless install/update, used for testing. Exit code 0 on success.</summary>
    private async Task InstallOnlyAsync()
    {
        try
        {
            var settings = Settings.Load();
            var latest = await RobloxDeployment.GetLatestVersionAsync(settings.Channel);
            if (!RobloxDeployment.IsInstalled(latest.VersionGuid))
                await RobloxDeployment.InstallAsync(settings.Channel, latest.VersionGuid, null);
            var state = State.Load();
            state.InstalledVersionGuid = latest.VersionGuid;
            state.InstalledVersion = latest.Version;
            Modifications.WriteFastFlags(latest.VersionGuid, settings.FastFlags);
            Modifications.Apply(latest.VersionGuid, state, settings.ApplyModifications);
            state.Save();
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
