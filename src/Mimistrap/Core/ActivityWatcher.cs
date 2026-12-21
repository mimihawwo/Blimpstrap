using System.Text.RegularExpressions;

namespace Mimistrap.Core;

/// <summary>There is no "public": the log gives no reliable proof of it, so nothing may treat a server as joinable.</summary>
public enum ServerType { Unknown, Private, Reserved }

public record GameSession(long PlaceId, string JobId, ServerType ServerType, DateTime JoinedAt);

/// <summary>Follows the Roblox client log to know which game the player is in.</summary>
public partial class ActivityWatcher
{
    private const string Joining = "[FLog::Output] ! Joining game";
    private const string LoadTime = "[FLog::GameJoinLoadTime] Report game_join_loadtime:";
    private const string Teleport = "[FLog::UgcExperienceController] UgcExperienceController: doTeleport: joinScriptUrl";
    // builds differ in which of these they write; either one confirms a pending join
    private const string JoinedA = "[FLog::Network] serverId:";
    private const string JoinedB = "[FLog::Network] Replicator created:";
    private const string Disconnected = "[FLog::Network] Time to disconnect replication data:";
    private const string Leaving = "[FLog::SingleSurfaceApp] leaveUGCGameInternal";

    [GeneratedRegex(@"! Joining game '([0-9a-f\-]{36})' place ([0-9]+) at ([0-9\.]+)")]
    private static partial Regex JoiningRegex();

    [GeneratedRegex(@"JoinTypeId""?%3a(\d+)%2c", RegexOptions.IgnoreCase)]
    private static partial Regex TeleportTypeRegex();

    public event Action<GameSession>? GameJoined;
    public event Action? GameLeft;

    /// <summary>A join or teleport has started and has neither finished nor been cancelled.</summary>
    public bool JoinPending => _pending is not null || _teleporting;

    private (long placeId, string jobId)? _pending;
    private ServerType _type;
    private bool _inGame, _teleporting;

    public static HashSet<string> ExistingLogs() => Directory.Exists(Paths.RobloxLogs)
        ? Directory.GetFiles(Paths.RobloxLogs, "*Player*.log").ToHashSet(StringComparer.OrdinalIgnoreCase)
        : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <param name="before">Logs that existed just before the client started. They belong to other sessions.</param>
    public async Task WatchAsync(HashSet<string> before, CancellationToken ct)
    {
        string? logFile = null;
        for (int i = 0; i < 60 && logFile is null; i++)
        {
            logFile = ExistingLogs().Where(f => !before.Contains(f)).OrderBy(File.GetCreationTimeUtc).FirstOrDefault();
            if (logFile is null) await Task.Delay(1000, ct);
        }
        if (logFile is null) { Logger.Write("[WARN] No Roblox log file found, session features are off"); return; }

        await using var stream = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        while (!ct.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(ct);
            if (line is null) { await Task.Delay(500, ct); continue; }
            HandleLine(line);
        }
    }

    /// <summary>Public so it can be tested with recorded lines.</summary>
    public void HandleLine(string line)
    {
        if (line.Contains(Teleport))
        {
            var m = TeleportTypeRegex().Match(line);
            _type = m.Success && m.Groups[1].Value is "4" or "6" ? ServerType.Reserved : ServerType.Unknown;
            _teleporting = true;
        }
        else if (line.Contains(LoadTime))
        {
            if (line.Contains("RequestPrivateGame") || line.Contains("GameDetailPageJSHybridEvent")) _type = ServerType.Private;
        }
        else if (line.Contains(Joining))
        {
            var m = JoiningRegex().Match(line);
            if (m.Success && long.TryParse(m.Groups[2].Value, out var place)) _pending = (place, m.Groups[1].Value);
        }
        else if ((line.Contains(JoinedA) || line.Contains(JoinedB)) && _pending is { } p)
        {
            var session = new GameSession(p.placeId, p.jobId, _type, DateTime.UtcNow);
            Forget();
            _inGame = true;
            Logger.Write("Joined a game");
            GameJoined?.Invoke(session);
        }
        else if (line.Contains(Leaving))
        {
            Forget(); // the player left on purpose, also when the join had not finished
            Left();
        }
        else if (line.Contains(Disconnected))
        {
            // during a teleport the old server disconnects while the next join is already on its way
            if (!_inGame && !_teleporting) Forget();
            Left();
        }
    }

    private void Forget() { _pending = null; _type = ServerType.Unknown; _teleporting = false; }

    private void Left()
    {
        if (!_inGame) return;
        _inGame = false;
        Logger.Write("Left the game");
        GameLeft?.Invoke();
    }
}
