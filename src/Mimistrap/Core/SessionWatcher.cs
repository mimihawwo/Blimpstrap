using System.Diagnostics;

namespace Mimistrap.Core;

/// <summary>
/// Runs while one Roblox client is open: Discord, window title and icon, history, exit on leave.
/// Ends with the client, so nothing stays in the background. Everything here runs on the UI thread.
/// </summary>
public class SessionWatcher
{
    private readonly Settings _settings;
    private readonly Process _roblox;
    private readonly LaunchResult _launch;
    private readonly ActivityWatcher _watcher;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<Task> _work = new();
    private GameSession? _current;
    private GameInfo? _info;
    private DiscordPresence? _presence;

    /// <summary>Roblox's protection ended a game. Raised once.</summary>
    public event Action? Kicked;
    private bool _wasKicked;

    public SessionWatcher(Settings settings, LaunchResult launch)
    {
        _settings = settings; _launch = launch; _roblox = launch.Process;
        _watcher = new() { Pace = TimeSpan.FromMilliseconds(Views.GameOverlay.IsNeeded(settings) ? 60 : 500) };
    }

    private static bool DiscordWanted(Settings s) => s.DiscordMode != "Off";

    public static bool IsNeeded(Settings s) =>
        DiscordWanted(s) || s.GameNameInTitle || s.GameIconOnWindow || s.Borderless || s.KeepHistory || s.ExitOnLeave
        || s.MultiInstance || s.ShadersEnabled || Views.GameOverlay.IsNeeded(s) || s.Programs.Any(p => p.CloseAfter)
        || Fleasion.IsOn(s); // all last as long as the window does

    public async Task RunAsync()
    {
        if (!IsNeeded(_settings)) return;
        using var window = new RobloxWindow(_roblox);
        using var overlay = Views.GameOverlay.IsNeeded(_settings) ? new Views.GameOverlay(_settings, () => window.Handle) : null;
        if (overlay is not null)
        {
            var place = _launch.Place; // only the first game comes from the link
            _watcher.JoinStarted += () => { overlay.Start(place); place = null; };
            _watcher.JoinFound += overlay.Joining;
            _watcher.JoinLoaded += overlay.Loaded;
            _watcher.JoinEnded += overlay.Stop;
        }
        _watcher.Kicked += () => { if (_wasKicked) return; _wasKicked = true; Logger.Write("Roblox kicked the player (268)"); Kicked?.Invoke(); };
        _watcher.GameJoined += s => _work.Add(Guard(OnJoinedAsync(s, window)));
        _watcher.GameLeft += () => _work.Add(Guard(OnLeftAsync(window)));
        _work.Add(Guard(_watcher.WatchAsync(_launch.LogsBefore, _cts.Token)));
        _work.Add(Guard(_settings.Borderless ? window.FillScreenAsync(_cts.Token) : window.KeepAboveTaskbarAsync(_cts.Token)));
        if (DiscordWanted(_settings)) _work.Add(Guard(OwnPresenceAsync()));

        await _roblox.WaitForExitAsync();
        _cts.Cancel();
        _current = null;
        await Task.WhenAll(_work.ToArray());
        Logger.Write("Roblox exited");
    }

    private static async Task Guard(Task t)
    {
        try { await t; }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Logger.Write(ex, "Session feature failed"); }
    }

    /// <summary>
    /// Only one session drives Discord at a time. The others wait and take over when it ends.
    /// Stays on the UI thread because a mutex belongs to the thread that took it.
    /// </summary>
    private async Task OwnPresenceAsync()
    {
        using var mutex = new Mutex(false, "Mimistrap_ActivityWatcher");
        while (true)
        {
            bool owned;
            try { owned = mutex.WaitOne(0); } catch (AbandonedMutexException) { owned = true; }
            if (owned) break;
            await Task.Delay(2000, _cts.Token);
        }
        try
        {
            _presence = new DiscordPresence(_settings);
            if (_current is { } s && _info is not null) _presence.ShowGame(s, _info);
            while (true)
            {
                if (!_watcher.JoinPending) _presence.Refresh();
                await Task.Delay(2000, _cts.Token);
            }
        }
        finally
        {
            _presence?.Dispose();
            _presence = null;
            mutex.ReleaseMutex();
        }
    }

    private async Task OnJoinedAsync(GameSession s, RobloxWindow window)
    {
        _current = s;
        _info = null;
        var info = await RobloxApi.GetGameInfoAsync(s.PlaceId).WaitAsync(_cts.Token);
        if (!ReferenceEquals(_current, s)) return; // left or teleported meanwhile
        _info = info;
        _presence?.ShowGame(s, info);
        if (_settings.KeepHistory) History.Add(s, info?.Name ?? $"Place {s.PlaceId}");
        window.Restore();
        if (_settings.GameNameInTitle && info is not null) window.SetTitle($"Roblox - {info.Name}");
        if (_settings.GameIconOnWindow && info?.IconUrl is { } url) await window.SetIconAsync(url, _cts.Token);
    }

    private async Task OnLeftAsync(RobloxWindow window)
    {
        _current = null;
        _info = null;
        _presence?.Clear();
        window.Restore();
        // With a second client around it isn't certain whose game ended, so never close anything then.
        if (!_settings.ExitOnLeave || !_launch.OnlyClient) return;
        await Task.Delay(5000, _cts.Token);
        // a teleport or a new join that is still loading is not leaving, however long it takes
        if (_current is not null || _watcher.JoinPending || LaunchController.RunningClients() > 1) return;
        Logger.Write("Left the game, closing Roblox");
        window.Close();
    }
}
