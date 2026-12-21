using System.Text.Json.Nodes;

namespace Mimistrap.Core;

public record PresetOption(string Label, IReadOnlyDictionary<string, string> Flags);

/// <summary>A named setting that is stored as one or more FastFlags. First option is always "leave it to Roblox".</summary>
public record EnginePreset(string Id, string Section, string Title, string Description, string Keywords, PresetOption[] Options)
{
    /// <summary>Longer explanation behind the (?).</summary>
    public string? Help { get; init; }
    /// <summary>The options are steps on a slider.</summary>
    public bool IsSlider { get; init; }
    public IEnumerable<string> FlagNames => Options.SelectMany(o => o.Flags.Keys).Distinct();
    public bool IsSwitch => !IsSlider && Options.Length == 2;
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
        new("quality", "Graphics", "Graphics quality", "Keeps one level, whatever the slider in Roblox says.", "textures level frm render distance performance lighting voxel shadow map future post processing bloom 21",
            [Default("Chosen in Roblox"), .. Enumerable.Range(1, 21).Select(n => Opt($"{n}", ("DFIntDebugFRMQualityLevelOverride", $"{n}")))])
            { IsSlider = true, Help = "Roblox has 21 levels, but its own menu only has 10 steps. 1 is the fastest and 21 looks best. Roblox removed the flags for lighting, shadows and effects, but a low level still turns most of that off." },
        new("msaa", "Graphics", "Anti-aliasing quality (MSAA)", "Smooths the edges of things. More costs more graphics power.", "edge smoothing anti aliasing antialiasing",
            [Default("Automatic"), Opt("Off (1x)", ("FIntDebugForceMSAASamples", "1")), Opt("2x", ("FIntDebugForceMSAASamples", "2")), Opt("4x", ("FIntDebugForceMSAASamples", "4"))]),
        new("terrain", "Graphics", "Disable terrain textures", "Flat colours instead of terrain detail.", "performance low end no",
            [Default("Off"), On(("FIntTerrainArraySliceSize", "0"))]),
        new("grass", "Graphics", "Disable grass", "Hides the moving grass on terrain.", "terrain performance no",
            [Default("Off"), Opt("On", ("FIntFRMMinGrassDistance", "0"), ("FIntFRMMaxGrassDistance", "0"))]),
        new("sky", "Graphics", "Gray sky", "Replaces the sky with plain gray.", "grey",
            [Default("Off"), On(("FFlagDebugSkyGray", "True"))]),
        new("dpi", "Graphics", "Preserve rendering quality with display scaling", "For a sharp picture when Windows scaling is above 100%.", "dpi blurry full quality",
            [Default("Off"), On(("DFFlagDisableDPIScale", "True"))])
            { Help = "Roblox lowers the picture quality when Windows makes text and apps bigger. This keeps the real resolution of your screen, which costs more graphics power." },
        new("renderer", "Graphics", "Rendering mode", "Try another one if Roblox runs badly or shows glitches.", "graphics system directx d3d11 vulkan opengl renderer api",
            [Default("Automatic"), Opt("Direct3D 11", ("FFlagDebugGraphicsPreferD3D11", "True")), Opt("Vulkan", ("FFlagDebugGraphicsPreferVulkan", "True")), Opt("OpenGL", ("FFlagDebugGraphicsPreferOpenGL", "True"))])
            { Help = "This only asks Roblox. It can still pick another one." },
        new("exclusive-fullscreen", "Graphics", "Exclusive fullscreen with Alt+Enter", "Windows handles Alt+Enter instead of Roblox.", "latency let windows handle",
            [Default("Off"), On(("FFlagHandleAltEnterFullscreenManually", "False"))])
            { Help = "Gives real exclusive fullscreen on some PCs only. It does not hide the title bar." },

        new("fullscreen-title", "Screen", "Disable full-screen title bar", "Stops it from showing when the mouse touches the top of the screen.", "alt enter titlebar no",
            [Default("Off"), On(("FIntFullscreenTitleBarTriggerDelayMillis", "3600000"))]),
        new("hide-gui", "Screen", "Enable ability to hide GUIs", "Hides game and Roblox menus with keyboard shortcuts.", "coregui hud clean allow hiding menus",
            [Default("Off"), On(("DFIntCanHideGuiGroupId", "32380007"))])
            { Help = "Ctrl+Shift+G, B, C and N each hide a different part. It only works if your account is in the Roblox group 32380007." },

        // The client has its own title bar in a test (FFlagCustomTitleBarM1Enabled9, server settings of 21 December 2026).
        new("title-bar", "Window", "Title bar", "Roblox is testing a title bar of its own. Pick the one you like better.", "native windows nav bar navigation titlebar border frame caption",
            [Default("Roblox decides"), Opt("The one from Windows", ("FFlagCustomTitleBarM1Enabled9", "False")), Opt("Roblox's own", ("FFlagCustomTitleBarM1Enabled9", "True"))]),

        // Names checked in client 0.751 (Documents\Mimistrap-video\analysis\classic-flags.md). Older eras have no flag left.
        new("old-menu", "Classic menus", "Escape menu", "The narrow side menu from 2020 to 2022 can miss some newer settings.", "esc in game menu old legacy v3",
            new[] { Default("Current"), Opt("2020 to 2022 side menu", ("FIntNewInGameMenuPercentRollout3", "100")),
                Opt("Current, without the latest redesign", ("FIntNewInGameMenuPercentRollout3", "0"), ("FFlagRefactorPeoplePage9", "False"), ("FFlagRefactorHelpPage5", "False"), ("FFlagSwitchOverToAbuseReportMenuV2", "False")) }),
        new("old-topbar", "Classic menus", "Old top bar", "Separate chat and menu buttons, like 2020 to 2023. It also brings the shiny logo from 2021 and the thin health bar.", "topbar chrome unibar",
            new[] { Default("Off"), On(("FFlagEnableInGameMenuChrome", "False"), ("FFlagTopBarRefactor2", "False")) }),
        new("old-leaderboard", "Classic menus", "Old leaderboard", "The player list from before the 2026 redesign.", "playerlist players",
            new[] { Default("Off"), On(("FFlagPlayerListReskin4", "False")) }),
        new("old-chatbar", "Classic menus", "Old chat box", "The place where you type, from before its redesign.", "chat input bar",
            new[] { Default("Off"), On(("FFlagExpChatNewInputBar4", "False"), ("FFlagExpChatNewInputBarDictation", "False")) }),
        new("old-loading", "Classic menus", "Old joining screen", "The screen from before the tilted picture of 2026.", "loading join tilt",
            new[] { Default("Off"), On(("FFlagEnableTiltLoadingScreen5", "False")) }),
        new("old-backpack", "Classic menus", "Old tool bar", "The numbered boxes from before the 2026 test. If your account isn't in that test, you already have them.", "backpack hotbar inventory tools gear",
            new[] { Default("Off"), On(("FFlagEnableNewBackpackV5", "False")) }),
        // Names read from UniversalApp.rbxm of client 0.751. The Classic app theme has no switch left in it.
        new("old-home", "Classic menus", "Old Home screen", "The Home code from before the 2026 rebuild, without the new side panel and with your name on the page itself. Roblox still fills it with today's games and tiles, so it is close to the pictures, not the same.", "home page app start side bar more navigation",
            new[] { Default("Off"), On(("FFlagLuaAppEnableSduiHomePage3", "False"), ("FFlagEnableFlyoutSidePanel15", "False"), ("FFlagLuaAppMoveProfileIntoTopBar", "False"), ("FFlagLuaAppMoveProfileIntoTopBarIXP", "False")) }),
    };

    /// <summary>The old low-end settings. Terrain only does something while Fleasion is on.</summary>
    public static readonly (string Id, int Option)[] OlderPc = { ("quality", 1), ("msaa", 1), ("grass", 1), ("terrain", 1) };

    /// <summary>True when a setting on the page is switched to an option that uses this flag.</summary>
    public static bool Sets(JsonObject flags, string name) => All.Any(p => p.FlagNames.Contains(name) && p.Current(flags) > 0);
}
