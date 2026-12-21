using System.Diagnostics;
using System.Windows;
using Mimistrap.Loaders;
using Mimistrap.Views;

namespace Mimistrap.Core;

/// <summary>One launch, start to finish: launch window, Roblox, then the background session features.</summary>
public class LaunchController
{
    private readonly Settings _settings;
    private readonly string? _uri;
    private readonly CancellationTokenSource _cts = new();

    public LaunchController(Settings settings, string? uri) { _settings = settings; _uri = uri; }

    public async Task RunAsync()
    {
        var running = RunningClients();
        if (running > 0 && _settings.ConfirmSecondLaunch
            && !Ui.Confirm("Roblox is already running. Starting it again can end the game you are in.\n\nContinue?"))
            return;

        var loader = LoaderCatalog.Create(_settings);
        var sound = StartupSound.Play(_settings);
        loader.CancelRequested += () =>
        {
            _cts.Cancel();
            sound?.Stop();
            loader.SetStatus("Cancelling...");
        };
        loader.SetStatus("Starting...");
        loader.SetProgress(null);
        loader.Show();

        LaunchResult result;
        try
        {
            var launcher = new Launcher(_settings);
            launcher.Status += s => loader.Dispatcher.BeginInvoke(() => { if (!_cts.IsCancellationRequested) loader.SetStatus(s); });
            launcher.ProgressChanged += p => loader.Dispatcher.BeginInvoke(() => loader.SetProgress(p));
            // off the UI thread, so Cancel also works while files are being unpacked
            result = await Task.Run(() => launcher.PrepareAndLaunchAsync(_uri, _cts.Token));
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested) { Logger.Write("Launch cancelled"); return; }
        catch (Exception ex)
        {
            Logger.Write(ex, "Launch failed");
            loader.CloseLoader();
            Ui.Warn($"Could not launch Roblox:\n\n{ex.Message}");
            return;
        }
        finally
        {
            sound?.Stop();
            loader.CloseLoader();
        }

        // both end before the app does, so the cleaner is never cut off halfway
        var maintenance = Task.Run(() =>
        {
            try
            {
                Cleaner.Run(_settings);
                if (State.Load().InstalledVersionGuid is { } keep) RobloxDeployment.Cleanup(keep);
            }
            catch (Exception ex) { Logger.Write(ex, "Maintenance failed"); }
        });
        await new SessionWatcher(_settings, result).RunAsync();
        await maintenance;
    }
    public static int RunningClients()
    {
        var all = Process.GetProcessesByName("RobloxPlayerBeta");
        var n = all.Count(p => { try { return p.MainWindowHandle != IntPtr.Zero; } catch { return false; } });
        foreach (var p in all) p.Dispose();
        return n;
    }
}

/// <summary>Optional sound while the launch window is open. Stops on cancel.</summary>
public static class StartupSound
{
    public static System.Windows.Media.MediaPlayer? Play(Settings s)
    {
        if (string.IsNullOrWhiteSpace(s.LoaderSoundPath) || !File.Exists(s.LoaderSoundPath)) return null;
        var player = new System.Windows.Media.MediaPlayer { Volume = Math.Clamp(s.LoaderSoundVolume, 0, 1) };
        player.MediaFailed += (_, e) => Logger.Write(e.ErrorException, "Startup sound failed");
        player.Open(new Uri(s.LoaderSoundPath));
        player.Play();
        return player;
    }
}
