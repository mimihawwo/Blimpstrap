namespace Mimistrap.Core;

/// <summary>Shows the current Roblox game on Discord, with optional Blimpstrap branding.</summary>
public sealed class DiscordPresence(Settings settings) : IDisposable
{
    private readonly DiscordClient _client = new(settings.DiscordApplication);

    /// <summary>Takes the game info ready-made, so nothing slow can happen between the check and the update.</summary>
    public void ShowGame(GameSession session, GameInfo? info) => _client.Show(Activity(settings, session, info));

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

    public void Clear() => _client.Show(null);
    public void Dispose() => _client.Dispose();
}
