using DiscordRPC;

namespace Mimistrap.Core;

/// <summary>
/// "Customizing Blimpstrap" on Discord while the settings window is open. It has its own Discord application,
/// so the status of Roblox stays next to it.
/// </summary>
public sealed class EditorPresence : IDisposable
{
    private readonly DateTime _since = DateTime.UtcNow;
    private DiscordRpcClient? _client;
    private string _id = "";
    private (string Page, ActivityType Type)? _shown;

    /// <summary>Competing while Roblox is open, because "Playing" is taken by the game then.</summary>
    public static ActivityType TypeFor(int robloxWindows) => robloxWindows > 0 ? ActivityType.Competing : ActivityType.Playing;

    public static bool Wanted(Settings s) => s.DiscordWhileEditing && s.DiscordEditorAppId.Length > 0 && s.DiscordEditorAppId.All(char.IsAsciiDigit);

    /// <summary>Called when the page changes and every few seconds. Sends only what is new.</summary>
    public void Update(Settings settings, string page, int robloxWindows)
    {
        try
        {
            if (!Wanted(settings)) { Stop(); return; }
            if (_id != settings.DiscordEditorAppId)
            {
                Stop();
                _client = new DiscordRpcClient(_id = settings.DiscordEditorAppId);
                _client.Initialize();
            }
            var now = (page, TypeFor(robloxWindows));
            if (_shown == now) return;
            _client!.SetPresence(new RichPresence
            {
                Type = now.Item2, Details = "Customizing Blimpstrap", State = $"On the {page} page", Timestamps = new Timestamps(_since),
                Assets = new Assets { LargeImageKey = "blimpstrap", LargeImageText = "Blimpstrap" },
            });
            _shown = now;
        }
        catch (Exception ex) { Logger.Write(ex, "Discord could not show the settings window"); Stop(); }
    }

    private void Stop()
    {
        var client = _client;
        (_client, _id, _shown) = (null, "", null);
        if (client is null) return;
        try { client.ClearPresence(); } catch { }
        client.Dispose();
    }

    public void Dispose() => Stop();
}
