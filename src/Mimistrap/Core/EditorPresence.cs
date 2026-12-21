namespace Mimistrap.Core;

/// <summary>
/// "Customizing Blimpstrap" on Discord while the settings window is open. Discord shows one activity per application, so while a
/// launcher shows Roblox there, this one stays silent and only tells that launcher the page. See <see cref="DiscordPresence"/>.
/// </summary>
public sealed class EditorPresence : IDisposable
{
    private readonly DateTime _since = DateTime.UtcNow;
    private DiscordClient? _client;
    private Beacon? _beacon;
    private string _id = "";

    /// <summary>Competing while Roblox is open but not shown by Blimpstrap, because "Playing" is taken by the game then.</summary>
    public static ActivityKind KindFor(int robloxWindows) => robloxWindows > 0 ? ActivityKind.Competing : ActivityKind.Playing;

    /// <summary>Called when the page changes and every few seconds. Sends only what is new.</summary>
    public void Update(Settings settings, string page, int robloxWindows)
    {
        if (!settings.DiscordWhileEditing || _id != settings.DiscordApplication) Dispose();
        if (!settings.DiscordWhileEditing) return;
        (_beacon ??= new Beacon(Beacon.Editing)).Set(page);
        if (Beacon.Read(Beacon.Playing) is not null) { _client?.Show(null); return; }
        _client ??= new DiscordClient(_id = settings.DiscordApplication);
        _client.Show(new("Blimpstrap", KindFor(robloxWindows), "Customizing Blimpstrap", $"On the {page} page", _since, DiscordActivity.Logo, "Blimpstrap"));
    }

    public void Dispose()
    {
        _beacon?.Dispose();
        _beacon = null;
        _client?.Dispose();
        (_client, _id) = (null, "");
    }
}
