using System.Diagnostics;

namespace Mimistrap.Core;

/// <summary>
/// Runs while one Roblox client is open: Discord, window title and icon, history, exit on leave.
/// Ends with the client, so nothing stays in the background.
/// </summary>
public class SessionWatcher
{
    private readonly Settings _settings;
    private readonly Process _roblox;
    private readonly DateTime _launchedAt;
    private GameSession? _current;
    private DiscordPresence? _presence;
    private int _joinCount;

    public SessionWatcher(Settings settings, Process roblox, DateTime launchedAt)
    {
        _settings = settings; _roblox = roblox; _launchedAt = launchedAt;
    }

    private bool DiscordWanted => _settings.DiscordMode != "Off" && !string.IsNullOrWhiteSpace(_settings.DiscordAppId);

    public static bool IsNeeded(Settings s) =>
        (s.DiscordMode != "Off" && !string.IsNullOrWhiteSpace(s.DiscordAppId))
        || s.GameNameInTitle || s.GameIconOnWindow || s.KeepHistory || s.ExitOnLeave;

    public async Task RunAsync()
    {
        if (!IsNeeded(_settings)) return;
        using var window = new RobloxWindow(_roblox);
        using var cts = new CancellationTokenSource();
        var watcher = new ActivityWatcher();
        watcher.GameJoined += s => _ = OnJoinedAsync(s, window);
        watcher.GameLeft += () => _ = OnLeftAsync(window);

        var log = watcher.WatchAsync(_launchedAt, cts.Token);
        var presence = DiscordWanted ? OwnPresenceAsync(cts.Token) : Task.CompletedTask;

        await _roblox.WaitForExitAsync();
        cts.Cancel();
        foreach (var t in new[] { log, presence })
            try { await t; } catch (OperationCanceledException) { } catch (Exception ex) { Logger.Write(ex, "Session watcher"); }
        Logger.Write("Roblox exited");
    }

    /// <summary>
    /// Only one session drives Discord at a time. The others wait and take over when it ends.
    /// Stays on the UI thread because a mutex belongs to the thread that took it.
    /// </summary>
    private async Task OwnPresenceAsync(CancellationToken ct)
    {
        using var mutex = new Mutex(false, "Mimistrap_ActivityWatcher");
        while (true)
        {
            bool owned;
            try { owned = mutex.WaitOne(0); } catch (AbandonedMutexException) { owned = true; }
            if (owned) break;
            await Task.Delay(2000, ct);
        }
        try
        {
            _presence = new DiscordPresence(_settings);
            if (_current is { } s) await _presence.ShowGameAsync(s);
            await Task.Delay(Timeout.Infinite, ct);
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
        var join = ++_joinCount;
        var info = await RobloxApi.GetGameInfoAsync(s.PlaceId);
        if (join != _joinCount || _current is null) return; // left or teleported meanwhile
        if (_presence is not null) await _presence.ShowGameAsync(s);
        if (_settings.KeepHistory) History.Add(s, info?.Name ?? $"Place {s.PlaceId}");
        window.Restore();
        if (_settings.GameNameInTitle && info is not null) window.SetTitle($"Roblox - {info.Name}");
        if (_settings.GameIconOnWindow && info?.IconUrl is { } url) await window.SetIconAsync(url);
    }

    private async Task OnLeftAsync(RobloxWindow window)
    {
        _current = null;
        var join = ++_joinCount;
        _presence?.Clear();
        window.Restore();
        if (!_settings.ExitOnLeave) return;
        await Task.Delay(5000); // a teleport joins the next place within this time
        if (join == _joinCount && _current is null) { Logger.Write("Left the game, closing Roblox"); window.Close(); }
    }
}
