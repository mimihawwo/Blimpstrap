namespace Mimistrap.Core;

/// <summary>One answer to "Which Roblox do you want?" on the Mods page: a choice for every row under "Old menus".</summary>
/// <param name="Text">What you see with it.</param>
/// <param name="Gone">What Blimpstrap can't bring back.</param>
/// <param name="Joining">See <see cref="ModPresets.JoiningStyles"/>.</param>
/// <param name="TopBar">See <see cref="OldMenus.TopBar"/>.</param>
/// <param name="Font">The menu font, see <see cref="ModPresets.MenuFont"/>.</param>
/// <param name="EscapeMenu">Option of the preset "old-menu".</param>
/// <param name="Others">Option of all other presets for menus: 0 = today, 1 = the older one.</param>
public record Era(string Id, string Name, string Text, string Gone, string? Joining, string? TopBar, string? Font, int EscapeMenu, int Others);

/// <summary>Everything under "Old menus" on the Mods page. Some of it is drawn by Blimpstrap, the rest is FastFlags.</summary>
public static class OldMenus
{
    private const string Closest = "Can't come back: the blue-grey Escape menu and the leaderboard made of separate boxes. You get the closest newer ones.";

    // Nothing is left in Roblox of the menus from before 2020, so the two oldest eras use the one from 2023: it has the same tabs and buttons.
    public static readonly Era[] Eras =
    [
        new("today", "Today", "Roblox as it is now.", "", null, null, null, 0, 0),
        new("2024", "2024 to 2025", "The Escape menu without its 2026 pages, the blurred joining screen, and the older leaderboard, chat box and Home.",
            "Can't come back: the games Home showed back then.", "2022", null, null, 2, 1),
        new("2021", "2021 to 2023", "The side menu when you press Esc, square buttons at the top, the blurred joining screen and the wide letters.",
            "Can't come back: the old chat window. Only the box you type in gets older.", "2022", "2020", "2020", 1, 1),
        new("2018", "2018 to 2020", "The wide bar at the top, the grey joining screen with the game's picture, and the narrow letters.", Closest, "2018", "2015", "2014", 2, 1),
        new("2015", "2015 to 2017", "The wide bar at the top, the dark joining screen with the blue ring, and the narrow letters.", Closest, "2017", "2015", "2014", 2, 1),
    ];

    private static readonly EnginePreset Bar = EnginePresets.All.First(p => p.Id == "old-topbar");

    /// <summary>The rows that are only FastFlags. The top bar is not one of them, because one of its looks is drawn.</summary>
    public static IEnumerable<EnginePreset> Presets => EnginePresets.All.Where(p => p.Section == "Classic menus" && p != Bar);

    private static int Option(this Era era, EnginePreset p) => p.Id == "old-menu" ? era.EscapeMenu : era.Others;

    /// <summary>Null = Roblox's own, "2020" = its older code, "2015" = drawn by Blimpstrap, "custom" = flags set by hand.</summary>
    public static string? TopBar(Settings s) => ModPresets.HasWideTopBar(s) ? "2015" : Bar.Current(s.FastFlags) switch { 0 => null, 1 => "2020", _ => "custom" };

    public static void SetTopBar(Settings s, string? style)
    {
        Bar.Set(s.FastFlags, style == "2020" ? 1 : 0);
        ModPresets.Set(s.Mods, ModPresets.TopBar, style == "2015" ? "2015" : null);
    }

    public static void SetJoining(Settings s, string? style)
    {
        ModPresets.Set(s.Mods, ModPresets.Joining, style);
        s.FastFlags.Remove(ModPresets.TiltFlag);
    }

    /// <summary>Sets every row to this era. Nothing else changes.</summary>
    public static void Apply(Settings s, Era era)
    {
        SetJoining(s, era.Joining);
        SetTopBar(s, era.TopBar);
        ModPresets.Set(s.Mods, ModPresets.MenuFont, era.Font);
        foreach (var p in Presets) p.Set(s.FastFlags, era.Option(p));
    }

    /// <summary>The era all rows are set to, or null when they are a mix.</summary>
    public static Era? Active(Settings s) => Eras.FirstOrDefault(era =>
        ModPresets.JoiningStyle(s) == era.Joining && TopBar(s) == era.TopBar && s.Mods.Presets.GetValueOrDefault(ModPresets.MenuFont) == era.Font
        && Presets.All(p => p.Current(s.FastFlags) == era.Option(p)));
}
