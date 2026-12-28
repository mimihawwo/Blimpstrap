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
        using var gate = Fleasion.Gate();
        var held = false;
        void LetGo() { if (held) gate.Release(); held = false; }
        try { await RunAsync(() => held = held || gate.WaitOne(0), LetGo); }
        finally
        {
            LetGo();
            if (Fleasion.IsHidden(_settings) && Fleasion.OursRunning() && RunningClients() == 0 && gate.WaitOne(0))
                try { await Fleasion.CloseAsync(); } finally { gate.Release(); }
        }
    }

    /// <param name="holdFleasion">From here on another session must not close Fleasion.</param>
    /// <param name="letGoOfFleasion">Roblox is open, which protects it from then on.</param>
    private async Task RunAsync(Action holdFleasion, Action letGoOfFleasion)
    {
        FleasionWarning.AskOnce(_settings);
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
            holdFleasion();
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
        // on its own thread, so neither Roblox nor the session waits until it is read
        var message = result.Fleasion.ChangedWhileOpen ? Task.Run(() => Ui.Warn(ChangedWhileOpen)) : Task.CompletedTask;
        if (_settings.ShadersEnabled && _settings.ShadersVersion == "Official")
            try { Shaders.Start(minimized: true); } catch (Exception ex) { Logger.Write(ex, "Shaders could not start"); }
        if (result.Fleasion.InUse) result = await FollowRestartAsync(result);
        if (_settings.ShadersEnabled && _settings.ShadersVersion != "Official" && _settings.ShadersPatched && BlimpShade.IsInstalled)
        {
            var roblox = result.Process;
            _ = Task.Run(async () =>
            {
                var (ok, error) = await BlimpShade.InjectWhenReadyAsync(roblox);
                if (ok) return;
                Logger.Write($"BlimpShade injection failed: {error}");
                Ui.Warn($"BlimpShade could not be injected:\n\n{error}");
            });
        }
        letGoOfFleasion();
        using var ended = new CancellationTokenSource();
        var reached = result.Fleasion.LogFrom is { } from ? Fleasion.ReachedAsync(from, result.Process, ended.Token) : Task.FromResult<bool?>(null);
        Companions.SetPriority(result.Process, _settings.Priority);
        Companions.Start(_settings);
        var session = new SessionWatcher(_settings, result with { Place = PlaceIn(_uri) });
        if (result.Fleasion.InUse) session.Kicked += () =>
        {
            Fleasion.Pause("Roblox kicked you out of a game while it was on.");
            message = Task.WhenAll(message, Task.Run(() => Ui.Warn(KickedMessage))); // right away, before the player joins again
        };
        await session.RunAsync();
        await JudgeFleasionAsync(reached, ended);
        if (_settings.ShadersEnabled && _settings.ShadersVersion == "Official" && RunningClients() == 0) Shaders.Stop();
        if (RunningClients() == 0) ShaderFrameLimit.Restore();
        if (SessionWatcher.IsNeeded(_settings) && RunningClients() == 0) Companions.Close(_settings);
        await maintenance;
        await message; // the app ends after this, and would take the message with it
    }

    private const string ChangedWhileOpen =
        "Fleasion was already open for another Roblox window, so your latest changes to old menus or Fast Flags may not count in this game yet.\n\n" +
        "Close all Roblox windows and start Roblox again. Then they do.";

    private const string KickedMessage =
        "Roblox kicked you out of the game because something about it looked wrong (error 268). Fleasion was on, and that is the most likely reason.\n\n" +
        "Close Roblox before you join again. To protect your account, Blimpstrap starts it without Fleasion from now on, so old menus and other flags that need it do nothing. " +
        "Fleasion is used again when it or Roblox gets an update. You can change that on the Fleasion page.";

    private const string NotReached =
        "Fleasion doesn't work with this version of Roblox. Blimpstrap starts Roblox without it from now on, until one of the two gets an update.\n\nOld menus and other flags that need it do nothing until then.";

    /// <summary>When the flags never arrived, the next launches go without Fleasion.</summary>
    private static async Task JudgeFleasionAsync(Task<bool?> reached, CancellationTokenSource ended)
    {
        bool? arrived = null;
        try { if (!reached.IsCompleted) ended.Cancel(); arrived = await reached; }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Logger.Write(ex, "Fleasion's log could not be read"); }
        if (arrived is { } a) Logger.Write(a ? "Fleasion reached Roblox's settings" : "Fleasion never reached Roblox's settings");
        if (arrived != false) return;
        Fleasion.Pause("It could not reach this version of Roblox.");
        await Task.Run(() => Ui.Warn(NotReached));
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
