using System.Text.RegularExpressions;

namespace Mimistrap.Core;

/// <summary>Unknown is treated as private everywhere: a join link is only shown with positive evidence of a public server.</summary>
public enum ServerType { Unknown, Public, Private, Reserved }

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

    [GeneratedRegex(@"referral_page:([^,\s]*)", RegexOptions.IgnoreCase)]
    private static partial Regex ReferralRegex();

    public event Action<GameSession>? GameJoined;
    public event Action? GameLeft;

    private (long placeId, string jobId)? _pending;
    private ServerType _nextType = ServerType.Unknown;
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

    /// <summary>Public so it can be tested with recorded lines.</summary>
    public void HandleLine(string line)
    {
        if (line.Contains(Teleport))
        {
            var m = TeleportTypeRegex().Match(line);
            _nextType = m.Success && m.Groups[1].Value is "4" or "6" ? ServerType.Reserved : ServerType.Unknown;
        }
        else if (line.Contains(LoadTime))
        {
            var m = ReferralRegex().Match(line);
            if (!m.Success || m.Groups[1].Value.Length == 0) return;
            if (line.Contains("RequestPrivateGame") || line.Contains("GameDetailPageJSHybridEvent")) _nextType = ServerType.Private;
            else if (_nextType == ServerType.Unknown && line.Contains("RequestGame")) _nextType = ServerType.Public;
        }
        else if (line.Contains(Joining))
        {
            var m = JoiningRegex().Match(line);
            if (m.Success && long.TryParse(m.Groups[2].Value, out var place)) _pending = (place, m.Groups[1].Value);
        }
        else if ((line.Contains(JoinedA) || line.Contains(JoinedB)) && _pending is { } p)
        {
            _inGame = true;
            var session = new GameSession(p.placeId, p.jobId, _nextType, DateTime.UtcNow);
            _pending = null;
            _nextType = ServerType.Unknown;
            Logger.Write($"Joined place {session.PlaceId} ({session.ServerType})");
            GameJoined?.Invoke(session);
        }
        else if (line.Contains(Disconnected) || line.Contains(Leaving))
        {
            // a cancelled join must not count as joined later
            if (line.Contains(Leaving)) _pending = null;
            if (!_inGame) return;
            _inGame = false;
            Logger.Write("Left game");
            GameLeft?.Invoke();
        }
    }
}