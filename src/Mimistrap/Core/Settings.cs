using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mimistrap.Core;

public class Settings
{
    // --- Roblox ---
    public string Channel { get; set; } = "LIVE";

    /// <summary>Raw FastFlags written to ClientSettings/ClientAppSettings.json.</summary>
    public JsonObject FastFlags { get; set; } = new();

    // --- Discord Rich Presence ---
    public bool DiscordRpcEnabled { get; set; } = true;

    /// <summary>Show that the game was launched with Mimistrap (small icon and tooltip).</summary>
    public bool ShowMimistrapBranding { get; set; } = false;
    public bool ShowGameCreator { get; set; } = true;
    public bool ShowJoinButton { get; set; } = false;
    public bool ShowGamePageButton { get; set; } = true;

    /// <summary>
    /// Discord application ID. Create an app at discord.com/developers named "Roblox"
    /// and upload art assets named "roblox" and "mimistrap".
    /// </summary>
    public string DiscordAppId { get; set; } = "";

    // --- Launcher behaviour ---
    public bool ApplyModifications { get; set; } = true;

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static Settings Load()
    {
        try
        {
            if (File.Exists(Paths.SettingsFile))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(Paths.SettingsFile), JsonOpts) ?? new();
        }
        catch (Exception ex)
        {
            Logger.Write(ex, "Failed to load settings, using defaults");
        }
        return new();
    }

    public void Save()
    {
        Paths.EnsureCreated();
        File.WriteAllText(Paths.SettingsFile, JsonSerializer.Serialize(this, JsonOpts));
    }
}

/// <summary>Launcher state that is not user-facing (installed version, applied mods...).</summary>
public class State
{
    public string? InstalledVersionGuid { get; set; }
    public string? InstalledVersion { get; set; }
    public List<string> AppliedModFiles { get; set; } = new();

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static State Load()
    {
        try
        {
            if (File.Exists(Paths.StateFile))
                return JsonSerializer.Deserialize<State>(File.ReadAllText(Paths.StateFile), JsonOpts) ?? new();
        }
        catch (Exception ex)
        {
            Logger.Write(ex, "Failed to load state");
        }
        return new();
    }

    public void Save()
    {
        Paths.EnsureCreated();
        File.WriteAllText(Paths.StateFile, JsonSerializer.Serialize(this, JsonOpts));
    }
}
