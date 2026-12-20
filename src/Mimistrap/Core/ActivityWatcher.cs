using System.Text.RegularExpressions;

namespace Mimistrap.Core;

public enum ServerType { Public, Private, Reserved }

public record GameSession(long PlaceId, string JobId, ServerType ServerType, DateTime JoinedAt);

/// <summary>Tails the Roblox client log to know which game the player is in.</summary>
public partial class ActivityWatcher
{
    private const string JoiningEntry = "[FLog::Output] ! Joining game";
    private const string JoiningPrivate = "[FLog::GameJoinUtil] GameJoinUtil::joinGamePostPrivateServer";
    private const string JoiningReserved = "[FLog::GameJoinUtil] GameJoinUtil::initiateTeleportToReservedServer";
    private const string JoinedEntry = "[FLog::Network] serverId:";
    private const string DisconnectedEntry = "[FLog::Network] Time to disconnect replication data:";
    private const string LeavingEntry = "[FLog::SingleSurfaceApp] leaveUGCGameInternal";

    [GeneratedRegex(@"! Joining game '([0-9a-f\-]{36})' place ([0-9]+) at ([0-9\.]+)")]
    private static partial Regex JoiningRegex();

    public event Action<GameSession>? GameJoined;
    public event Action? GameLeft;

    private ServerType _pendingType = ServerType.Public;
    private (long placeId, string jobId)? _pending;
    private bool _inGame;

    public async Task WatchAsync(DateTime launchedAt, CancellationToken ct)
    {
        var logFile = await WaitForLogFileAsync(launchedAt, ct);
        if (logFile is null) { Logger.Write("[WARN] No Roblox log file found, presence disabled"); return; }
        Logger.Write($"Watching log {logFile}");

        await using var stream = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);

        while (!ct.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(ct);
            if (line is null) { await Task.Delay(500, ct); continue; }
            HandleLine(line);
        }
    }

    private static async Task<string?> WaitForLogFileAsync(DateTime launchedAt, CancellationToken ct)
    {
        for (int i = 0; i < 60 && !ct.IsCancellationRequested; i++)
        {
            if (Directory.Exists(Paths.RobloxLogs))
            {
                var file = new DirectoryInfo(Paths.RobloxLogs)
                    .GetFiles("*Player*.log")
                    .Where(f => f.CreationTime >= launchedAt.AddSeconds(-5))
                    .OrderByDescending(f => f.CreationTime)
                    .FirstOrDefault();
                if (file is not null) return file.FullName;
            }
            await Task.Delay(1000, ct);
        }
        return null;
    }

    private void HandleLine(string line)
    {
        if (line.Contains(JoiningPrivate)) _pendingType = ServerType.Private;
        else if (line.Contains(JoiningReserved)) _pendingType = ServerType.Reserved;
        else if (line.Contains(JoiningEntry))
        {
            var m = JoiningRegex().Match(line);
            if (m.Success) _pending = (long.Parse(m.Groups[2].Value), m.Groups[1].Value);
        }
        else if (line.Contains(JoinedEntry) && _pending is { } p)
        {
            _inGame = true;
            var session = new GameSession(p.placeId, p.jobId, _pendingType, DateTime.UtcNow);
            _pending = null;
            _pendingType = ServerType.Public;
            Logger.Write($"Joined place {session.PlaceId} ({session.ServerType})");
            GameJoined?.Invoke(session);
        }
        else if ((line.Contains(DisconnectedEntry) || line.Contains(LeavingEntry)) && _inGame)
        {
            _inGame = false;
            Logger.Write("Left game");
            GameLeft?.Invoke();
        }
    }
}
