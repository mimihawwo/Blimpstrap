using System.Text.Json.Nodes;

namespace Mimistrap.Core;

public record PresetOption(string Label, IReadOnlyDictionary<string, string> Flags);

/// <summary>A named setting that is stored as one or more FastFlags. First option is always "leave it to Roblox".</summary>
public record EnginePreset(string Id, string Section, string Title, string Description, string Keywords, PresetOption[] Options)
{
    public IEnumerable<string> FlagNames => Options.SelectMany(o => o.Flags.Keys).Distinct();
    public bool IsSwitch => Options.Length == 2;
    public bool Supported => FlagNames.All(f => FlagCatalog.Status(f) != FlagStatus.Ignored);

    /// <summary>Index of the option that matches the flags, or -1 when they were set to something else by hand.</summary>
    public int Current(JsonObject flags)
    {
        for (int i = Options.Length - 1; i > 0; i--)
            if (Options[i].Flags.All(f => Flags.Is(flags, f.Key, f.Value))
                && FlagNames.Except(Options[i].Flags.Keys).All(n => !flags.ContainsKey(n)))
                return i;
        return FlagNames.Any(flags.ContainsKey) ? -1 : 0;
    }

    public void Set(JsonObject flags, int option)
    {
        foreach (var n in FlagNames.ToList()) flags.Remove(n);
        foreach (var (k, v) in Options[option].Flags) flags[k] = v;
    }
}

public static class EnginePresets
{
    private static readonly Dictionary<string, string> None = new();

    private static PresetOption On(params (string, string)[] flags) => Opt("On", flags);
    private static PresetOption Opt(string label, params (string Name, string Value)[] flags) => new(label, flags.ToDictionary(f => f.Name, f => f.Value));
    private static PresetOption Default(string label = "Default") => new(label, None);

    public static readonly EnginePreset[] All =
    {
        new("fullscreen-title", "Screen", "No title bar in fullscreen", "Moving the mouse to the top no longer brings down the window bar.", "alt enter titlebar",
            new[] { Default("Off"), On(("FIntFullscreenTitleBarTriggerDelayMillis", "3600000")) }),
        new("exclusive-fullscreen", "Screen", "Let Windows handle Alt+Enter", "Alt+Enter then uses exclusive fullscreen on some PCs. This is not the same as hiding the title bar.", "latency exclusive fullscreen",
            new[] { Default("Off"), On(("FFlagHandleAltEnterFullscreenManually", "False")) }),
        new("dpi", "Screen", "Full quality with display scaling", "Renders at the real screen resolution when Windows scaling is above 100%.", "dpi blurry preserve rendering quality",
            new[] { Default("Off"), On(("DFFlagDisableDPIScale", "True")) }),
        new("hide-gui", "Screen", "Allow hiding menus with shortcuts", "Ctrl+Shift+G, B, C and N hide game and Roblox menus. Your account must be a member of the Roblox group 32380007.", "coregui hud clean",
            new[] { Default("Off"), On(("DFIntCanHideGuiGroupId", "32380007")) }),

        new("quality", "Graphics", "Graphics quality", "Holds the quality at one level, whatever the slider in Roblox says.", "textures level frm render distance performance",
            new[] { Default("Chosen in Roblox"), Q("Lowest", 1), Q("Low", 6), Q("Medium", 11), Q("High", 16), Q("Highest", 21) }),
        new("msaa", "Graphics", "Edge smoothing (MSAA)", "More smoothing costs more graphics power.", "anti aliasing antialiasing",
            new[] { Default("Automatic"), Opt("Off (1x)", ("FIntDebugForceMSAASamples", "1")), Opt("2x", ("FIntDebugForceMSAASamples", "2")), Opt("4x", ("FIntDebugForceMSAASamples", "4")) }),
        new("terrain", "Graphics", "No terrain textures", "Flat colours instead of terrain detail. Helps older PCs.", "performance low end",
            new[] { Default("Off"), On(("FIntTerrainArraySliceSize", "0")) }),
        new("sky", "Graphics", "Gray sky", "Replaces the sky with plain gray.", "grey",
            new[] { Default("Off"), On(("FFlagDebugSkyGray", "True")) }),
        new("grass", "Graphics", "No grass", "Hides the moving grass on terrain. Helps older PCs.", "terrain performance",
            new[] { Default("Off"), Opt("On", ("FIntFRMMinGrassDistance", "0"), ("FIntFRMMaxGrassDistance", "0")) }),
        new("renderer", "Graphics", "Graphics system", "A request only: Roblox may still pick another one. Change it if Roblox runs badly or shows glitches.", "directx d3d11 vulkan opengl renderer api",
            new[] { Default("Automatic"), Opt("Direct3D 11", ("FFlagDebugGraphicsPreferD3D11", "True")), Opt("Vulkan", ("FFlagDebugGraphicsPreferVulkan", "True")), Opt("OpenGL", ("FFlagDebugGraphicsPreferOpenGL", "True")) }),

        // Names checked in client 0.751 (Documents\Mimistrap-video\analysis\classic-flags.md). Older eras have no flag left.
        new("old-menu", "Classic menus", "Escape menu", "The narrow side menu from 2020 to 2022 can miss some newer settings.", "esc in game menu old legacy v3",
            new[] { Default("Current"), Opt("2020 to 2022 side menu", ("FIntNewInGameMenuPercentRollout3", "100")),
                Opt("Current, without the latest redesign", ("FIntNewInGameMenuPercentRollout3", "0"), ("FFlagRefactorPeoplePage9", "False"), ("FFlagRefactorHelpPage5", "False"), ("FFlagAbuseReportMenuV2", "False")) }),
        new("old-topbar", "Classic menus", "Old top bar", "Separate chat and menu buttons, like 2020 to 2023.", "topbar chrome unibar",
            new[] { Default("Off"), On(("FFlagEnableInGameMenuChrome", "False"), ("FFlagTopBarRefactor2", "False")) }),
        new("old-leaderboard", "Classic menus", "Old leaderboard", "The player list from before the 2026 redesign.", "playerlist players",
            new[] { Default("Off"), On(("FFlagPlayerListReskin4", "False")) }),
        new("old-chatbar", "Classic menus", "Old chat box", "The place where you type, from before its redesign.", "chat input bar",
            new[] { Default("Off"), On(("FFlagExpChatNewInputBar4", "False"), ("FFlagExpChatNewInputBarDictation", "False")) }),
        new("old-loading", "Classic menus", "Old joining screen", "The screen from before the tilted picture of 2026.", "loading join tilt",
            new[] { Default("Off"), On(("FFlagEnableTiltLoadingScreen5", "False")) }),
    };

    /// <summary>The old low-end settings. Terrain only does something while Fleasion is on.</summary>
    public static readonly (string Id, int Option)[] OlderPc = { ("quality", 1), ("msaa", 1), ("grass", 1), ("terrain", 1) };

    private static PresetOption Q(string label, int level) => Opt(label, ("DFIntDebugFRMQualityLevelOverride", level.ToString()));

    /// <summary>True when a setting on the page is switched to an option that uses this flag.</summary>
    public static bool Sets(JsonObject flags, string name) => All.Any(p => p.FlagNames.Contains(name) && p.Current(flags) > 0);
}
