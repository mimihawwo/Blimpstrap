using DiscordRPC;

namespace Mimistrap.Core;

/// <summary>Shows the current Roblox game on Discord, with optional Mimistrap branding.</summary>
public sealed class DiscordPresence : IDisposable
{
    private readonly DiscordRpcClient _client;
    private readonly Settings _settings;

    public DiscordPresence(Settings settings)
    {
        _settings = settings;
        _client = new DiscordRpcClient(settings.DiscordAppId);
        _client.Initialize();
    }

    public async Task ShowGameAsync(GameSession session)
    {
        var info = await RobloxApi.GetGameInfoAsync(session.PlaceId);
        var name = info?.Name ?? "a Roblox experience";

        var presence = new RichPresence
        {
            Details = Trim(name),
            State = _settings.ShowGameCreator && info is not null
                ? Trim($"by {info.Creator}{(info.CreatorVerified ? " ✓" : "")}")
                : session.ServerType switch
                {
                    ServerType.Private => "In a private server",
                    ServerType.Reserved => "In a reserved server",
                    _ => null,
                },
            Timestamps = new Timestamps(session.JoinedAt),
            Assets = new Assets
            {
                LargeImageKey = info?.IconUrl ?? "roblox",
                LargeImageText = Trim(name),
                SmallImageKey = _settings.ShowMimistrapBranding ? "mimistrap" : "roblox",
                SmallImageText = _settings.ShowMimistrapBranding ? "Launched with Mimistrap" : "Roblox",
            },
        };

        var buttons = new List<Button>();
        if (_settings.ShowJoinButton && session.ServerType == ServerType.Public)
            buttons.Add(new Button
            {
                Label = "Join server",
                Url = $"roblox://experiences/start?placeId={session.PlaceId}&gameInstanceId={session.JobId}",
            });
        if (_settings.ShowGamePageButton)
            buttons.Add(new Button { Label = "See game page", Url = $"https://www.roblox.com/games/{session.PlaceId}" });
        if (buttons.Count > 0) presence.Buttons = buttons.ToArray();

        _client.SetPresence(presence);
    }

    public void Clear() => _client.ClearPresence();

    private static string Trim(string s) => s.Length <= 128 ? s : s[..125] + "...";

    public void Dispose()
    {
        try { _client.ClearPresence(); } catch { }
        _client.Dispose();
    }
}
