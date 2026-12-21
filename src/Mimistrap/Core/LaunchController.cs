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
        if (loader.ShowsGame) _ = ShowGameAsync(loader);

        LaunchResult result;
        try
        {
            var launcher = new Launcher(_settings);
            launcher.Status += s => loader.Dispatcher.BeginInvoke(() => { if (!_cts.IsCancellationRequested) loader.SetStatus(s); });
            launcher.BuildFound += v => loader.Dispatcher.BeginInvoke(() => loader.SetBuild(LoaderCatalog.ChannelName(_settings.Channel), v));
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
        if (_settings.ShadersEnabled)
            try { Shaders.Start(minimized: true); } catch (Exception ex) { Logger.Write(ex, "Shaders could not start"); }
        if (result.WithFleasion) result = await FollowRestartAsync(result);
        Companions.SetPriority(result.Process, _settings.Priority);
        Companions.Start(_settings);
        await new SessionWatcher(_settings, result).RunAsync();
        if (_settings.ShadersEnabled && RunningClients() == 0) Shaders.Stop();
        if (SessionWatcher.IsNeeded(_settings) && RunningClients() == 0) Companions.Close(_settings);
        await maintenance;
    }

    /// <summary>Fills in the game for the styles that show it. The launch never waits for this.</summary>
    private async Task ShowGameAsync(LoaderWindow loader)
    {
        try
        {
            if (PlaceIn(_uri) is not { } place || await RobloxApi.GetGameInfoAsync(place) is not { } game || _cts.IsCancellationRequested) return;
            loader.SetGame(game.Name, game.Creator, null, null);
            var icon = RobloxApi.GetPictureAsync(game.IconUrl, _cts.Token);
            var picture = await RobloxApi.GetPictureAsync(await RobloxApi.GetWidePictureAsync(game.UniverseId, _cts.Token), _cts.Token);
            loader.SetGame(game.Name, game.Creator, await icon, picture);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Logger.Write(ex, "The game could not be shown while loading"); }
    }

    /// <summary>The game in a launch link. The website escapes the address inside its own links.</summary>
    public static long? PlaceIn(string? uri) => string.IsNullOrWhiteSpace(uri) ? null : Shortcuts.ParsePlaceId(Uri.UnescapeDataString(uri));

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
