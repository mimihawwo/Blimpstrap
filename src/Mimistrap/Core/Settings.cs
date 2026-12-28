using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mimistrap.Core;

public class Settings
{
    // --- Roblox ---
    /// <summary>Roblox forbids channels an account is not enrolled in, so this is always the public release.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string Channel => "LIVE";

    /// <summary>Folder chosen by the user for Roblox itself. Null = %LOCALAPPDATA%\Mimistrap.</summary>
    public string? RobloxRoot { get; set; }

    /// <summary>The build every launch uses, such as version-c1f9d027352b4852. Null = always the newest.</summary>
    public string? RobloxVersion { get; set; }

    /// <summary>Raw FastFlags written to ClientSettings/ClientAppSettings.json (Player only).</summary>
    public JsonObject FastFlags { get; set; } = new();
    /// <summary>Which flags the old menus are made of. See <see cref="EnginePresets.Complete"/>.</summary>
    public int MenuFlags { get; set; } = CurrentMenuFlags;
    private const int CurrentMenuFlags = 6;
    /// <summary>Off keeps the flags in the settings, but Roblox starts without them.</summary>
    public bool ManageFastFlags { get; set; } = true;
    [System.Text.Json.Serialization.JsonIgnore]
    public JsonObject ActiveFastFlags => ManageFastFlags ? FastFlags : new();

    /// <summary>
    /// FastFlags written to Roblox on launch. Forces MSAA off while shaders are enabled and ready so ReShade/BlimpShade
    /// gets the main single-sampled depth buffer, without modifying the user's saved MSAA choice.
    /// </summary>
    public JsonObject LaunchFastFlags()
    {
        var flags = (JsonObject)ActiveFastFlags.DeepClone();
        if (ShaderFrameLimit.ShadersReady(this)) flags["FIntDebugForceMSAASamples"] = "1";
        return flags;
    }

    public bool ConfirmSecondLaunch { get; set; } = true;
    /// <summary>Allow several Roblox windows at once.</summary>
    public bool MultiInstance { get; set; } = false;
    public bool ExitOnLeave { get; set; } = false;
    /// <summary>Normal, AboveNormal or High.</summary>
    public string Priority { get; set; } = "Normal";
    public List<Companion> Programs { get; set; } = new();
    public List<FlagProfile> FlagProfiles { get; set; } = new();

    // --- Roblox window ---
    /// <summary>Append the experience name to the Roblox window title while in a game.</summary>
    public bool GameNameInTitle { get; set; } = false;
    /// <summary>Use the experience icon for the window and taskbar while in a game.</summary>
    public bool GameIconOnWindow { get; set; } = false;
    /// <summary>Removes the window frame and fills the screen.</summary>
    public bool Borderless { get; set; } = false;

    // --- Appearance ---
    public string Theme { get; set; } = "System"; // System, Light, Dark
    /// <summary>Colours of Blimpstrap's own windows, an id from Views/AppColours.</summary>
    public string AppColours { get; set; } = "blimp";
    /// <summary>A picture behind the settings, stored in <see cref="Paths.Base"/>. Null = only the colours.</summary>
    public string? AppPicture { get; set; }
    /// <summary>How much of that picture shows, 0.1 to 0.9.</summary>
    public double AppPictureStrength { get; set; } = 0.35;

    /// <summary>Id of a style in <see cref="Loaders.LoaderCatalog"/>.</summary>
    public string LoaderStyle { get; set; } = "classic-light";
    public string LoaderTitle { get; set; } = "Roblox";
    /// <summary>Built-in icon id, or "custom" to use LoaderIconPath.</summary>
    public string LoaderIcon { get; set; } = "late-2015";
    public string? LoaderIconPath { get; set; }
    public bool LoaderSpin { get; set; } = false;
    /// <summary>Shows the release channel and Roblox version in the top corners.</summary>
    public bool LoaderShowBuild { get; set; } = false;
    /// <summary>Shows Roblox's name for the build (version-...) instead of its number.</summary>
    public bool LoaderBuildName { get; set; } = false;
    /// <summary>Colours of the Blimp sky, a <see cref="Views.Sky"/> palette id.</summary>
    public string SkyColors { get; set; } = "dusk";
    /// <summary>The sky takes its colours from the time of day instead of <see cref="SkyColors"/>.</summary>
    public bool SkyFollowsTime { get; set; } = false;
    [System.Text.Json.Serialization.JsonIgnore]
    public string SkyPalette => SkyFollowsTime ? Views.SkyLook.Time : SkyColors;
    /// <summary>Short blimp scene when the settings window opens.</summary>
    public bool OpeningScene { get; set; } = true;
    public string? LoaderSoundPath { get; set; }
    public double LoaderSoundVolume { get; set; } = 0.4;

    // --- Discord Rich Presence ---
    /// <summary>Off, Roblox or Mimistrap.</summary>
    public string DiscordMode { get; set; } = "Roblox";
    public bool ShowGameCreator { get; set; } = true;
    public bool ShowElapsedTime { get; set; } = true;
    public bool ShowGameIcon { get; set; } = true;
    public bool ShowGamePageButton { get; set; } = true;

    /// <summary>The user's own Discord application. Empty = Blimpstrap's.</summary>
    public string DiscordAppId { get; set; } = "";
    /// <summary>The application every status belongs to. IDs are public, this is not a secret.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string DiscordApplication => DiscordAppId.Length > 0 && DiscordAppId.All(char.IsAsciiDigit) ? DiscordAppId : "1576964354467831979";
    /// <summary>"Customizing Blimpstrap" while the settings window is open.</summary>
    public bool DiscordWhileEditing { get; set; } = true;

    // --- Activity ---
    public bool KeepHistory { get; set; } = true;

    // --- Extras ---
    /// <summary>Off, Auto (only while it works) or Always.</summary>
    public string FleasionMode { get; set; } = "Off";
    /// <summary>Blimpstrap (no window or icon, starts and ends with Roblox) or Official (the app as its makers made it).</summary>
    public string FleasionVersion { get; set; } = "Blimpstrap";
    /// <summary>The user has read that Fleasion can get an account banned, and accepted that. Without it, Fleasion never starts.</summary>
    public bool FleasionAccepted { get; set; } = false;
    /// <summary>Mimi (BlimpShade, built from Luminex) or Official (Unishade).</summary>
    public string ShadersVersion { get; set; } = "Mimi";
    /// <summary>Start the ReShade overlay together with Roblox.</summary>
    public bool ShadersEnabled { get; set; } = false;
    /// <summary>The user confirmed that their installed Roblox is patched by a Hyperion-emulating executor, so BlimpShade may be injected.</summary>
    public bool ShadersPatched { get; set; } = false;
    /// <summary>BlimpShade menu key. ReShade format is written from this when shaders start.</summary>
    public string BlimpShadeMenuKey { get; set; } = "Home";
    /// <summary>BlimpShade effects on/off key.</summary>
    public string BlimpShadeSwitchKey { get; set; } = "Ctrl+F8";
    /// <summary>Highest frame rate of Roblox while the shaders are on. 0 = as chosen in Roblox, -1 = matched to the screen. See <see cref="ShaderFrameLimit"/>.</summary>
    public int ShadersFrameLimit { get; set; } = -1;

    // --- Mods ---
    /// <summary>Use the loose files in the Modifications folder.</summary>
    public bool ApplyModifications { get; set; } = false;
    public ModSettings Mods { get; set; } = new();

    /// <summary>Newer versions of Blimpstrap. Auto: installed before Roblox starts. Ask: only shown in the settings. Off: never looked for.</summary>
    public string Updates { get; set; } = "Auto";

    // --- Cleaner ---
    /// <summary>Delete selected files older than this many days after launch. 0 = never.</summary>
    public int CleanerDays { get; set; } = 0;
    public bool CleanDownloads { get; set; } = true;
    public bool CleanMimistrapLogs { get; set; } = true;
    public bool CleanRobloxLogs { get; set; } = false;

    public bool SetupDone { get; set; } = false;
    /// <summary>The user has read and accepted the terms of use of this launcher.</summary>
    public bool TermsAccepted { get; set; } = false;

    public string ToJson() => JsonSerializer.Serialize(this, JsonOpts);
    public Settings Clone() => JsonSerializer.Deserialize<Settings>(ToJson(), JsonOpts)!;

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static Settings Load()
    {
        if (!File.Exists(Paths.SettingsFile)) return new();
        try
        {
            var s = Parse(File.ReadAllText(Paths.SettingsFile));
            Paths.RobloxRoot = s.RobloxRoot;
            return s;
        }
        catch (Exception ex)
        {
            Logger.Write(ex, "Settings file is damaged, using defaults");
            try { File.Copy(Paths.SettingsFile, Path.Combine(Paths.Base, $"Settings.damaged-{DateTime.Now:yyyyMMdd-HHmmss}.json"), true); }
            catch (Exception copy) { Logger.Write(copy, "The damaged file could not be kept"); }
            return new();
        }
    }

    /// <summary>Reads settings, repairs missing values and carries over choices from v0.1.</summary>
    public static Settings Parse(string json)
    {
        var s = JsonSerializer.Deserialize<Settings>(json, JsonOpts) ?? new();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // read flags by hand: a duplicate name would otherwise only fail later, while the window opens
        s.FastFlags = new JsonObject();
        if (root.TryGetProperty("FastFlags", out var flags) && flags.ValueKind == JsonValueKind.Object)
            FlagImport.Read(flags.GetRawText(), s.FastFlags).ApplyTo(s.FastFlags);
        int menuFlags = root.TryGetProperty(nameof(MenuFlags), out _) ? s.MenuFlags : 0;
        if (menuFlags < 5) EnginePresets.Complete(s.FastFlags);
        s.MenuFlags = CurrentMenuFlags;

        var d = new Settings();
        s.Theme ??= d.Theme;
        s.AppColours ??= d.AppColours;
        if (!(s.AppPictureStrength is >= 0.1 and <= 0.9)) s.AppPictureStrength = d.AppPictureStrength;
        if (s.AppPicture is not null && Path.GetFileName(s.AppPicture) != s.AppPicture) s.AppPicture = null; // only a name, never a way out of our folder
        s.LoaderStyle ??= d.LoaderStyle;
        s.LoaderTitle ??= d.LoaderTitle;
        s.LoaderIcon ??= d.LoaderIcon;
        s.SkyColors ??= d.SkyColors;
        s.DiscordMode ??= d.DiscordMode;
        s.DiscordAppId ??= d.DiscordAppId;
        if (s.FleasionMode is not ("Off" or "Auto" or "Always")) s.FleasionMode = d.FleasionMode;
        if (s.FleasionVersion is not ("Blimpstrap" or "Official")) s.FleasionVersion = d.FleasionVersion;
        if (s.ShadersVersion is not ("Mimi" or "Official")) s.ShadersVersion = d.ShadersVersion;
        if (string.IsNullOrEmpty(s.BlimpShadeMenuKey) || !Shaders.Keys.Contains(s.BlimpShadeMenuKey)) s.BlimpShadeMenuKey = d.BlimpShadeMenuKey;
        if (string.IsNullOrEmpty(s.BlimpShadeSwitchKey) || !Shaders.Keys.Contains(s.BlimpShadeSwitchKey)) s.BlimpShadeSwitchKey = d.BlimpShadeSwitchKey;
        if (s.BlimpShadeMenuKey == s.BlimpShadeSwitchKey) s.BlimpShadeSwitchKey = d.BlimpShadeSwitchKey;
        if (s.ShadersFrameLimit is not (0 or -1) && s.ShadersFrameLimit is < 30 or > 1000) s.ShadersFrameLimit = d.ShadersFrameLimit;
        if (!Builds.IsId(s.RobloxVersion)) s.RobloxVersion = null;
        if (s.Updates is not ("Auto" or "Ask" or "Off")) s.Updates = d.Updates;
        if (!root.TryGetProperty("Updates", out _) && root.TryGetProperty("CheckForUpdates", out var look) && look.ValueKind == JsonValueKind.False) s.Updates = "Off"; // 0.10.2
        if (s.Priority is not ("Normal" or "AboveNormal" or "High")) s.Priority = d.Priority;
        s.Programs = (s.Programs ?? new()).Where(p => !string.IsNullOrWhiteSpace(p?.Path)).ToList();
        foreach (var p in s.Programs) p.Arguments ??= "";
        s.FlagProfiles = (s.FlagProfiles ?? new()).Where(p => !string.IsNullOrWhiteSpace(p?.Name) && p.Flags is not null).ToList();
        s.Mods ??= d.Mods;
        s.Mods.Repair();
        if (menuFlags < 6) OldMenus.Complete(s);
        if (!double.IsFinite(s.LoaderSoundVolume)) s.LoaderSoundVolume = d.LoaderSoundVolume;

        if (!root.TryGetProperty("DiscordMode", out _)) // written by v0.1
        {
            static bool Is(JsonElement r, string name, JsonValueKind kind) => r.TryGetProperty(name, out var v) && v.ValueKind == kind;
            if (Is(root, "DiscordRpcEnabled", JsonValueKind.False)) s.DiscordMode = "Off";
            else if (Is(root, "ShowMimistrapBranding", JsonValueKind.True)) s.DiscordMode = "Mimistrap";
            s.ApplyModifications = false; // was on by default and never came with the warning
        }
        return s;
    }

    /// <summary>
    /// Settings from a backup file. What belongs to this PC stays: the install folder, and the programs that start with
    /// Roblox, because a file from someone else must not be able to start anything here.
    /// </summary>
    public Settings Restore(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty(nameof(LoaderStyle), out _)) throw new JsonException();
            var s = Parse(json);
            s.RobloxRoot = RobloxRoot;
            s.RobloxVersion = RobloxVersion;
            s.Programs = Clone().Programs;
            s.SetupDone = SetupDone;
            s.TermsAccepted = TermsAccepted;
            s.FleasionAccepted = FleasionAccepted;
            return s;
        }
        catch (JsonException) { throw new InvalidDataException("That file is not a Blimpstrap backup."); }
    }

    public void Save()
    {
        Paths.EnsureCreated();
        var tmp = Paths.SettingsFile + ".tmp";
        File.WriteAllText(tmp, ToJson());
        File.Move(tmp, Paths.SettingsFile, true);
        Paths.RobloxRoot = RobloxRoot;
    }
}

/// <summary>Everything the Mod packs and Classic Roblox pages control.</summary>
public class ModSettings
{
    /// <summary>In order. Later packs win when two packs contain the same file.</summary>
    public List<ModPack> Packs { get; set; } = new();
    /// <summary>See <see cref="ModPresets"/>.</summary>
    public Dictionary<string, string> Presets { get; set; } = new();
    /// <summary>Pack ids and preset files to delete at the next launch.</summary>
    public List<string> Removed { get; set; } = new();

    public static bool IsPackId(string? id) => Guid.TryParseExact(id, "N", out _);

    /// <summary>Drops damaged entries, and removed files that are already gone.</summary>
    internal void Repair()
    {
        Packs = (Packs ?? new()).Where(p => IsPackId(p?.Id)).DistinctBy(p => p.Id).ToList();
        foreach (var p in Packs) p.Name ??= "";
        Presets = (Presets ?? new()).Where(p => p.Value is not null).ToDictionary();
        Removed = (Removed ?? new()).Where(n => n is not null
            && (Directory.Exists(Path.Combine(Paths.ModPacks, n)) || File.Exists(Path.Combine(Paths.PresetFiles, n)))).ToList();
    }
}
/// <summary>Launcher state that is not user-facing (installed version, applied mods...).</summary>
public class State
{
    public string? InstalledVersionGuid { get; set; }
    public string? InstalledVersion { get; set; }
    /// <summary>The newest build that was started. It stays while an older one is the default, so going back needs no download.</summary>
    public string? NewestVersionGuid { get; set; }
    /// <summary>See <see cref="RobloxDeployment.MarkOlderInstalls"/>.</summary>
    public bool VersionsMarked { get; set; }
    /// <summary>Set by Repair: the next launch installs Roblox again even if it looks complete.</summary>
    public bool Reinstall { get; set; }
    /// <summary>See <see cref="Paths.AppFolder"/>.</summary>
    public string? AppFolder { get; set; }
    /// <summary>A former place of the program that could not be emptied yet, because it was running from there.</summary>
    public string? OldAppFolder { get; set; }
    /// <summary>Where the settings window was, as left, top, width and height, and whether it filled the screen.</summary>
    public double[]? Window { get; set; }
    public bool WindowFull { get; set; }
    /// <summary>A release that could not be installed before a launch, so it isn't downloaded again each time. The settings still offer it.</summary>
    public string? FailedUpdate { get; set; }
    /// <summary>Roblox's own frame rate limit while a lower one is set for the shaders, and that lower one.</summary>
    public string? FrameRateBefore { get; set; }
    public string? FrameRateForShaders { get; set; }
    /// <summary>Who opened Roblox links before Blimpstrap did.</summary>
    public Dictionary<string, string> PreviousLinks { get; set; } = new();
    /// <summary>Flags the launcher put into Fleasion's list, so it can take exactly those out again.</summary>
    public List<string> FleasionFlags { get; set; } = new();
    /// <summary>Set after a kick, or when Fleasion could not reach Roblox.</summary>
    public FleasionPause? FleasionPause { get; set; }
    /// <summary>The Roblox build for which the user last confirmed their patched client. When a new build starts, BlimpShade auto-inject is switched off until they confirm again.</summary>
    public string? BlimpShadePatchedVersion { get; set; }
    /// <summary>Written up to 0.2. <see cref="Modifications"/> takes it over once.</summary>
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
