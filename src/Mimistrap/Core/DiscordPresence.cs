namespace Mimistrap.Core;

/// <summary>Shows Roblox and the current game on Discord, with optional Blimpstrap branding. While the settings window is open too, that is on top.</summary>
public sealed class DiscordPresence(Settings settings) : IDisposable
{
    private readonly DiscordClient _client = new(settings.DiscordApplication);
    private readonly Beacon _beacon = new(Beacon.Playing);
    private readonly DateTime _started = DateTime.UtcNow;
    private GameSession? _session;
    private GameInfo? _info;

    /// <summary>Takes the game info ready-made, so nothing slow can happen between the check and the update.</summary>
    public void ShowGame(GameSession session, GameInfo? info)
    {
        (_session, _info) = (session, info);
        Refresh();
    }

    /// <summary>Call it every few seconds, because the settings window can open and close meanwhile.</summary>
    public void Refresh()
    {
        var page = Beacon.Read(Beacon.Editing);
        _client.Show(WithEditor(_session is { } s ? Activity(settings, s, _info) : Home(settings, _started), page));
    }

    /// <summary>Roblox is open, but no game yet.</summary>
    public static DiscordActivity Home(Settings s, DateTime since) => new("Roblox")
    {
        Details = "Choosing a game",
        Since = s.ShowElapsedTime ? since : null,
        LargePicture = DiscordActivity.Logo,
        LargeText = "Blimpstrap",
    };

    /// <param name="page">The page that is open in the settings window, or null while it is closed.</param>
    public static DiscordActivity WithEditor(DiscordActivity activity, string? page) => page is null ? activity : activity with
    {
        State = "Customizing Blimpstrap", SmallPicture = DiscordActivity.Logo, SmallText = $"On the {page} page",
    };

    public static DiscordActivity Activity(Settings s, GameSession session, GameInfo? info)
    {
        bool branded = s.DiscordMode == "Mimistrap";
        var name = info?.Name ?? "a Roblox experience";
        return new("Roblox")
        {
            Details = name,
            State = s.ShowGameCreator && info is not null
                ? $"by {info.Creator}{(info.CreatorVerified ? " ✓" : "")}"
                : session.ServerType switch
                {
                    ServerType.Private => "In a private server",
                    ServerType.Reserved => "In a reserved server",
                    _ => null,
                },
            Since = s.ShowElapsedTime ? session.JoinedAt : null,
            LargePicture = (s.ShowGameIcon ? info?.IconUrl : null) ?? DiscordActivity.Logo,
            LargeText = name,
            SmallPicture = branded ? DiscordActivity.Logo : null,
            SmallText = branded ? "Launched with Blimpstrap" : null,
            ButtonLabel = s.ShowGamePageButton ? "See game page" : null,
            ButtonUrl = $"https://www.roblox.com/games/{session.PlaceId}",
        };
    }

    public void Clear()
    {
        (_session, _info) = (null, null);
        Refresh();
    }

    public void Dispose()
    {
        _beacon.Dispose();
        _client.Dispose();
    }
}
