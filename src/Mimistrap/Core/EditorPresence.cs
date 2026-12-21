namespace Mimistrap.Core;

/// <summary>"Customizing Blimpstrap" on Discord while the settings window is open.</summary>
public sealed class EditorPresence : IDisposable
{
    private readonly DateTime _since = DateTime.UtcNow;
    private DiscordClient? _client;
    private string _id = "";

    /// <summary>Competing while Roblox is open, because "Playing" is taken by the game then.</summary>
    public static ActivityKind KindFor(int robloxWindows) => robloxWindows > 0 ? ActivityKind.Competing : ActivityKind.Playing;

    /// <summary>Called when the page changes and every few seconds. Sends only what is new.</summary>
    public void Update(Settings settings, string page, int robloxWindows)
    {
        if (!settings.DiscordWhileEditing || _id != settings.DiscordApplication) Dispose();
        if (!settings.DiscordWhileEditing) return;
        _client ??= new DiscordClient(_id = settings.DiscordApplication);
        _client.Show(new("Blimpstrap", KindFor(robloxWindows), "Customizing Blimpstrap", $"On the {page} page", _since, DiscordActivity.Logo, "Blimpstrap"));
    }

    public void Dispose()
    {
        _client?.Dispose();
        (_client, _id) = (null, "");
    }
}
