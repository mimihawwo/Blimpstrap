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

    private readonly bool _update;

    /// <param name="update">Look for a newer Blimpstrap first. Off right after an update.</param>
    public LaunchController(Settings settings, string? uri, bool update = true) { _settings = settings; _uri = uri; _update = update; }

    public async Task RunAsync()
    {
        var running = RunningClients();
        // held until this window's session ends; every further launch takes over in turn
        using var several = _settings.MultiInstance ? MultiInstance.TryHold() : null;
        if (running > 0 && _settings.MultiInstance && several is null
            && !Ui.Confirm("The open Roblox window was started by another launcher, so it doesn't allow a second one. Close it and start both windows here.\n\nContinue anyway? This can end the game you are in."))
            return;
        if (running > 0 && !_settings.MultiInstance && _settings.ConfirmSecondLaunch
            && !Ui.Confirm("Roblox is already running. Starting it again can end the game you are in.\n\nContinue?"))
            return;

        var loader = Ui.InFront(LoaderCatalog.Create(_settings));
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
            launcher.BuildFound += v => loader.Dispatcher.BeginInvoke(() => loader.SetBuild(LoaderCatalog.ChannelName(_settings.Channel), _settings.LoaderBuildName ? v.VersionGuid : v.Version));
            launcher.ProgressChanged += p => loader.Dispatcher.BeginInvoke(() => loader.SetProgress(p));
            if (_update && await Task.Run(() => SelfUpdate.BeforeLaunchAsync(_settings, _uri ?? "-player",
                    s => loader.Dispatcher.BeginInvoke(() => { if (!_cts.IsCancellationRequested) loader.SetStatus(s); }),
                    p => loader.Dispatcher.BeginInvoke(() => loader.SetProgress(p)), _cts.Token)))
                return; // the new version goes on from here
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
                SelfUpdate.CleanUp();
                Cleaner.Run(_settings);
                if (State.Load() is { InstalledVersionGuid: { } used } state) RobloxDeployment.Cleanup(used, state.NewestVersionGuid);
            }
            catch (Exception ex) { Logger.Write(ex, "Maintenance failed"); }
        });
        if (_settings.ShadersEnabled)
            try { Shaders.Start(minimized: true); } catch (Exception ex) { Logger.Write(ex, "Shaders could not start"); }
        if (result.WithFleasion) result = await FollowRestartAsync(result);
        Companions.SetPriority(result.Process, _settings.Priority);
        Companions.Start(_settings);
        await new SessionWatcher(_settings, result).RunAsync();
        if (_settings.ShadersEnabled && RunningClients() == 0) Shaders.Stop();
        if (RunningClients() == 0) ShaderFrameLimit.Restore();
        if (SessionWatcher.IsNeeded(_settings) && RunningClients() == 0) Companions.Close(_settings);
        await maintenance;
    }

    /// <summary>Fleasion closes the new Roblox once and starts it again through itself. The session belongs to that second one.</summary>
    private static async Task<LaunchResult> FollowRestartAsync(LaunchResult first)
    {
        var started = first.Process.StartTime;
        using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try { await first.Process.WaitForExitAsync(wait.Token); }
        catch (OperationCanceledException) { return first; } // it was left alone
        for (int i = 0; i < 40; i++)
        {
            foreach (var p in Process.GetProcessesByName("RobloxPlayerBeta"))
            {
                try
                {
                    if (p.StartTime > started)
                    {
                        Logger.Write("Following the Roblox window that Fleasion started");
                        var logs = ActivityWatcher.ExistingLogs().Where(f => File.GetCreationTime(f) < p.StartTime).ToHashSet(StringComparer.OrdinalIgnoreCase);
                        return first with { Process = p, LogsBefore = logs };
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                p.Dispose();
            }
            await Task.Delay(500);
        }
        return first;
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
