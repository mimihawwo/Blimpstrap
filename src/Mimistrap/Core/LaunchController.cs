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
        if (running > 0 && !_settings.MultiInstance && _settings.ConfirmSecondLaunch
            && !Ui.Confirm("Roblox is already running. Starting it again can end the game you are in.\n\nContinue?"))
            return;

        using var multi = _settings.MultiInstance ? MultiInstance.Acquire(running > 0) : null;

        var loader = LoaderCatalog.Create(_settings);
        loader.CancelRequested += _cts.Cancel;
        var sound = StartupSound.Play(_settings);
        loader.SetStatus("Starting...");
        loader.SetProgress(null);
        loader.Show();

        Process roblox;
        var launchedAt = DateTime.Now;
        try
        {
            var launcher = new Launcher(_settings);
            launcher.Status += s => loader.Dispatcher.Invoke(() => loader.SetStatus(s));
            launcher.ProgressChanged += p => loader.Dispatcher.Invoke(() => loader.SetProgress(p));
            roblox = await launcher.PrepareAndLaunchAsync(_uri, _cts.Token);
        }
        catch (OperationCanceledException) { Logger.Write("Launch cancelled"); return; }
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

        _ = Task.Run(() => Cleaner.Run(_settings));
        await new SessionWatcher(_settings, roblox, launchedAt).RunAsync();
        if (multi is not null) while (RunningClients() > 0) await Task.Delay(3000);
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
