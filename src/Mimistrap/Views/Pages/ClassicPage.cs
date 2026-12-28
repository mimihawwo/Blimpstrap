using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class ClassicPage : PresetPage
{
    public override string Title => "Mods";
    public override string Group => "Main";
    public override string Glyph => "\uE90F";

    private const string Own = "Roblox's own";
    private const string Images = "Pictures (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp";
    private static readonly Dictionary<string, string> SideNames = new()
        { ["bk"] = "Back", ["dn"] = "Down", ["ft"] = "Front", ["lf"] = "Left", ["rt"] = "Right", ["up"] = "Up" };

    /// <summary>The rows for <see cref="OldMenus.Presets"/>. One without options is a plain switch, because a picture of it would show nothing.</summary>
    public static readonly Dictionary<string, (string Title, string Line, (string Label, string Picture)[] Options)> Menus = new()
    {
        ["old-menu"] = ("Escape menu", "What opens when you press Esc. The 2015 one has three big buttons.", [(Own, "esc-current"), ("2020 side menu", "esc-2020"), ("2023 menu", "esc-2023")]),
        ["old-leaderboard"] = ("Leaderboard", "The list of players in the top right corner.", [(Own, "leaderboard-new"), ("2020 to 2025", "leaderboard-old")]),
        ["old-chatbar"] = ("Chat box", "Where you type your messages.", [(Own, "chat-new"), ("2022 to 2025", "chat-old")]),
        ["old-hurt"] = ("Red flash when hurt", "The red edges when your character takes damage.", [(Own, "hurt-new"), ("Before 2026", "hurt-old")]),
        ["old-inspect"] = ("Inspect window", "Shows what another player is wearing.", [(Own, "inspect-new"), ("2019 to 2025", "inspect-old")]),
        ["old-home"] = ("Home screen", "The first page of the Roblox app. The games on it stay today's.", [(Own, "home-new"), ("Before 2026", "home-old")]),
        ["old-chat-tabs"] = ("Hide the Global chat tab", "Only the chat of the game, like before 2025. You can't talk to other servers then.", []),
        ["old-backpack"] = ("Keep the old tool bar", "The numbered boxes for your items. Roblox is testing a rebuilt one that looks almost the same.", []),
        ["old-shop"] = ("Old shop icon", "A little shop building instead of the basket.", []),
        ["old-green"] = ("Green play buttons", "Only while you use Roblox's own Classic theme, which you pick in Roblox's settings.", []),
    };

    private event Action? Refresh;

    public ClassicPage(Settings settings, FlagEditor editor) : base(settings, editor, "Bring back old looks and sounds, or use your own.")
    {
        var use = new CheckBox { Style = (Style)Application.Current.Resources["Switch"], IsChecked = Settings.ApplyModifications };
        use.Click += (_, _) => Settings.ApplyModifications = use.IsChecked == true;
        AutomationProperties.SetName(use, "Use files from the mods folder");
        var folder = Ui.Across(Ui.Button("Open folder", () => { Paths.EnsureCreated(); Ui.Open(Paths.Modifications); }), use);
        use.Margin = new Thickness(16, 0, 0, 0);
        Row("Mods folder", "Roblox files you put in by hand.", folder, "textures cursor font sound loose single files open")
            .Help("Use the same folders as Roblox, for example content\\sounds. While the switch is on, these files win over everything else on this page.");
        Link("Mod packs", "Textures, sounds and fonts from a ZIP file or folder.", "Mod packs", "import textures custom");

        Section("Presets");
        Pick("Death sound", "Roblox plays \"oof\" again. You can bring back \"ouch\" or use your own sound.", ModPresets.DeathSound,
            [new(null, "Oof (Roblox's own)"), new("ouch", "Ouch (2022 to 2025)")], "OGG sounds (*.ogg)|*.ogg", "old oof ouch reset")
            .Help("Your own sound must be an OGG Vorbis file. Some games play a sound of their own instead.");
        Pick("Mouse cursor", "Pick an old one or your own picture.", ModPresets.Cursor,
            [new(null, Own, () => Pictures.KnownCursor("now")),
             new("2013", "2013 (Angular)", () => Pictures.KnownCursor("2013")),
             new("2006", "2006 (Cartoony)", () => Pictures.KnownCursor("2006"))],
            "PNG pictures (*.png)|*.png", "mouse pointer arrow old", file => Pictures.Cursor(Read(file)))
            .Help("Your own cursor is a PNG picture. It is resized to 64 x 64 pixels for you. The middle of the picture is the point that clicks.");
        Pick("Avatar editor background", "The old one is the dressing room from before 2020.", ModPresets.AvatarBackground,
            [new(null, Own, () => Pictures.Embedded("avatar-new")), new("old", "Old (before 2020)", () => Pictures.Embedded("avatar-old"))], null, "old avatar editor 2020");
        Toggle("Old character sounds", "Walking and jumping sound like before 2014. Falling, landing and swimming are silent, as they were back then.",
            () => Settings.Mods.Presets.ContainsKey(ModPresets.CharacterSounds), v => ModPresets.Set(Settings.Mods, ModPresets.CharacterSounds, v ? "old" : null), "footsteps jump walk swim");
        Pick("Emoji", "The emoji you see in Roblox.", ModPresets.Emoji,
            [new(null, Own, () => Pictures.Embedded("emoji-roblox")),
             new("windows11.ttf", "Windows 11", () => EmojiSet("windows11.ttf", 22000, int.MaxValue)),
             new("windows10.ttf", "Windows 10", () => EmojiSet("windows10.ttf", 10240, 22000)),
             new("windows8.ttf", "Windows 8", () => EmojiSet("windows8.ttf", 9200, 10240))],
            "Fonts (*.ttf)|*.ttf", "emoticon smiley type", Pictures.Emoji)
            .Help("The Windows emoji are downloaded once from GitHub when you choose them. Your own emoji font must be a TTF file.");

        Section("Old menus");
        EraRow();
        var on = Ui.Button("Turn on", SetUpFleasion, accent: true);
        var needs = Row("Most old menus need Fleasion", "", on, "fleasion locked");
        Refresh += () =>
        {
            needs.Shown = OldMenus.Presets.Any(p => !p.Supported) && !FleasionReady;
            needs.Description = "It is off, so only the joining screen and the letters change. " + (Fleasion.IsInstalled ? "Turn it on here." : "Turn it on here, and Blimpstrap downloads it once (75 MB) when Roblox starts.");
        };
        Fold("Change single things", "Joining screen, top bar, Escape menu, leaderboard, chat, Home and more.", () =>
        {
            Refresh += JoiningRow();
            Refresh += TopBarRow();
            var rows = OldMenus.Presets.ToList();
            foreach (var p in rows.Where(p => !IsPlain(p))) AddMenu(p);
            Pick("Menu font", "The letters in Roblox's menus and Home. Works without Fleasion.", ModPresets.MenuFont,
                [new(null, Own, () => Pictures.Embedded("font-now")), new("2020", "2020 to 2024", () => Pictures.Embedded("font-2020")), new("2014", "2014 to 2020", () => Pictures.Embedded("font-2014"))],
                null, "text letters gotham montserrat source sans old builder");
            foreach (var p in rows.Where(IsPlain)) AddSwitch(p);
        }, "Old menus");

        Section("Miscellaneous");
        var font = new FontPicker(Settings.Mods);
        Row("Custom font", "Replaces all Roblox fonts, also the menu font above.", font, "text typeface ttf otf installed preview custom")
            .Help("Use a font from this PC, or a TTF or OTF file. Fonts that a game uploaded itself stay as they are.");
        Refresh += font.Refresh;
        Fold("Skybox", "Your own sky, for games that don't have one.", () =>
        {
            Row("All six sides", "Pick six pictures at once.", Ui.Across(Ui.Button("Choose files", ChooseSky), Ui.Button("Reset", ResetSky)), "sky background space clouds")
                .Help("The names of the pictures must end in bk (back), dn (down), ft (front), lf (left), rt (right) and up. They are resized to 1024 x 1024 pixels for you.");
            foreach (var side in ModPresets.SkySides)
                Pick(SideNames[side], "", ModPresets.Sky(side),
                    [new(null, Own, () => Pictures.Sky(ModPresets.RobloxFile($@"PlatformContent\pc\textures\sky\sky512_{side}.tex")) ?? Pictures.Embedded("sky-" + side))], Images, "sky skybox " + side, Pictures.Sky);
        });
    }

    public override void OnShown() { base.OnShown(); Refresh?.Invoke(); }

    private static bool IsPlain(EnginePreset p) => Menus.TryGetValue(p.Id, out var m) && m.Options.Length == 0;

    /// <summary>The one question that sets every row under "Old menus".</summary>
    private void EraRow()
    {
        var tiles = new PreviewTiles("Which Roblox do you want?", OldMenus.Eras.Select(e => new PreviewChoice(e.Id, e.Name, () => Pictures.Embedded("era-" + e.Id))));
        var (name, text, gone) = (Ui.Text("", 14, FontWeights.SemiBold), Ui.Text("", 13), Ui.Muted("", 12.5));
        name.Margin = new Thickness(0, 10, 0, 1);
        gone.Margin = new Thickness(0, 3, 0, 0);
        AutomationProperties.SetLiveSetting(name, AutomationLiveSetting.Polite);
        _showEra = () =>
        {
            var era = OldMenus.Active(Settings);
            tiles.Show(era?.Id ?? "");
            name.Text = era?.Name ?? "Your own mix";
            text.Text = era?.Text ?? "The single things below don't belong to one year. Pick a year to set them all at once.";
            gone.Text = era?.Gone ?? "";
            gone.Visibility = gone.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        };
        tiles.Chosen += id =>
        {
            Editor.Remember();
            OldMenus.Apply(Settings, OldMenus.Eras.First(e => e.Id == id));
            Refresh?.Invoke();
        };
        Row("Which Roblox do you want?", "One click sets all menus to that time, as close as Blimpstrap can get.", null, "era year old look everything " + string.Join(' ', OldMenus.Eras.Select(e => e.Name)))
            .Below(new StackPanel { Children = { tiles, name, text, gone } });
        Refresh += _showEra;
        _showEra();
    }

    private Action? _showEra;

    private bool FleasionReady => Fleasion.IsOn(Settings);

    private void SetUpFleasion()
    {
        FleasionWarning.TurnOn(Settings, Window.GetWindow(this));
        Refresh?.Invoke();
    }

    private static byte[]? Read(string? file) => File.Exists(file) ? File.ReadAllBytes(file) : null;

    /// <summary>A stored picture, the downloaded font, or before that the one of this Windows if it is the same generation.</summary>
    private static ImageSource? EmojiSet(string name, int fromBuild, int toBuild)
    {
        var build = Environment.OSVersion.Version.Build;
        return Pictures.Embedded("emoji-" + Path.GetFileNameWithoutExtension(name)) ?? Pictures.Emoji(Path.Combine(Paths.PresetFiles, name)) ?? (build >= fromBuild && build < toBuild
            ? Pictures.Emoji(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "seguiemj.ttf")) : null);
    }

    /// <summary>Drawn by <see cref="GameOverlay"/>, so these work for everyone.</summary>
    private Action JoiningRow()
    {
        var picker = new PreviewPicker("Joining screen");
        PreviewChoice[] choices = [new(null, Own, () => Pictures.Embedded("joining-new")), new("2017", "2015 to 2017", () => Pictures.Embedded("joining-2017")),
            new("2018", "2018 to 2020", () => Pictures.Embedded("joining-2018")), new("2022", "2021 to 2025", () => Pictures.Embedded("joining-2022"))];
        void Fill() => picker.Show(choices, ModPresets.JoiningStyle(Settings));
        picker.Chosen += style =>
        {
            if (Settings.FastFlags.ContainsKey(ModPresets.TiltFlag)) Editor.Remember();
            OldMenus.SetJoining(Settings, style);
            Fill();
            _showEra?.Invoke();
        };
        Row("Joining screen", "What you see while a game loads. Works without Fleasion.", picker, "old loading join 2015 2016 2017 2018 2019 2020 2021 2022 tilt " + string.Join(' ', choices.Select(c => c.Label)));
        Fill();
        return Fill;
    }

    private Action TopBarRow()
    {
        var picker = new PreviewPicker("Top bar");
        var preset = EnginePresets.All.First(p => p.Id == "old-topbar");
        PreviewChoice[] Choices() => [new(null, Own, () => Pictures.Embedded("topbar-new")), new("2020", "2020 to 2023" + (FleasionReady ? "" : " (needs Fleasion)"), () => Pictures.Embedded("topbar-old")),
            new("2015", "2015 to 2020" + (FleasionReady ? "" : " (needs Fleasion)"), () => Pictures.Embedded("topbar-2015"))];
        void Fill() => picker.Show(Choices(), OldMenus.TopBar(Settings));
        picker.Chosen += choice =>
        {
            if (choice is not null && !FleasionReady)
            {
                SetUpFleasion();
                if (!FleasionReady) { Fill(); return; }
            }
            if (preset.Current(Settings.FastFlags) != (choice is null ? 0 : 1)) Editor.Remember();
            OldMenus.SetTopBar(Settings, choice);
            Fill();
            _showEra?.Invoke();
        };
        Row("Top bar", "The buttons at the top of a game. Needs Fleasion.", picker, "old wide full width topbar unibar chrome hamburger 2015 2016 2017 2018 2019 2020 " + preset.Keywords)
            .Help("The one from 2020 also has the shiny logo from 2021 and the thin health bar. The one from 2015 has three lines instead of the logo, and Blimpstrap draws the dark strip behind the buttons.");
        Fill();
        return Fill;
    }

    private void AddMenu(EnginePreset p)
    {
        var (title, line, names) = Menus.GetValueOrDefault(p.Id, (p.Title, p.Description, []));
        var picker = new PreviewPicker(title);
        var choices = p.Options.Select((o, i) => i < names.Length
            ? new PreviewChoice(i.ToString(), names[i].Label, () => Pictures.Embedded(names[i].Picture)) : new PreviewChoice(i.ToString(), o.Label)).ToList();
        if (p.Id == "old-menu") choices.Add(new("2015", "2015 to 2020 (broken)", () => Pictures.Embedded("esc-2015"))); // see OldMenus.EscapeMenu
        void Fill()
        {
            picker.Show(choices, p.Id == "old-menu" ? OldMenus.EscapeMenu(Settings) : p.Current(Settings.FastFlags).ToString()); // -1 when the flags were set by hand
            picker.IsEnabled = p.Supported || FleasionReady || Screenshots.Active;
        }
        picker.Chosen += option =>
        {
            Editor.Remember();
            if (p.Id == "old-menu") OldMenus.SetEscapeMenu(Settings, option!);
            else p.Set(Settings.FastFlags, int.Parse(option!));
            if (p.Id == "old-menu" && option == "1" && OldMenus.TopBar(Settings) is null) { OldMenus.SetTopBar(Settings, "2020"); Refresh?.Invoke(); } // today's buttons would still open today's menu
            Fill();
            _showEra?.Invoke();
        };
        var row = Row(title, line, picker, $"{p.Title} {p.Description} {p.Keywords} old {string.Join(' ', choices.Select(c => c.Label))}");
        if (p.Id == "old-menu") row.Help("The 2020 side menu can miss some newer settings. It brings the 2020 top bar with it, because today's buttons don't open it. The 2023 one is today's menu without its newest pages. The one from 2015 is drawn over that one while it is open, so its buttons keep today's order — it works, but is currently broken/rough around the edges.");
        Refresh += Fill;
        Fill();
    }

    private void AddSwitch(EnginePreset p)
    {
        var (title, line, _) = Menus[p.Id];
        var box = new CheckBox { Style = (Style)Application.Current.Resources["Switch"] };
        void Fill()
        {
            box.IsChecked = p.Current(Settings.FastFlags) == 1;
            box.IsEnabled = p.Supported || FleasionReady || Screenshots.Active;
        }
        box.Click += (_, _) =>
        {
            Editor.Remember();
            p.Set(Settings.FastFlags, box.IsChecked == true ? 1 : 0);
            _showEra?.Invoke();
        };
        Row(title, line, box, $"{p.Title} {p.Description} {p.Keywords} old");
        Refresh += Fill;
        Fill();
    }

    /// <summary>A picker with the built-in choices, the user's current file, and a way to choose a file.</summary>
    /// <param name="filter">Null when own files make no sense for this slot.</param>
    /// <param name="preview">Draws one of the user's own files.</param>
    private SettingRow Pick(string title, string description, string slot, PreviewChoice[] builtIn, string? filter, string keywords, Func<string, ImageSource?>? preview = null)
    {
        PreviewPicker picker = null!;
        SettingRow row = null!;
        picker = new PreviewPicker(title, filter is null ? null : Browse);
        row = Row(title, description, picker, keywords + " " + string.Join(' ', builtIn.Select(b => b.Label)));

        void Fill()
        {
            var current = Settings.Mods.Presets.GetValueOrDefault(slot);
            var choices = builtIn.ToList();
            if (current is not null && choices.All(c => c.Value != current))
            {
                var file = Path.Combine(Paths.PresetFiles, current);
                bool exists = File.Exists(file);
                choices.Add(new(current, ModPresets.DisplayName(current) + (exists ? "" : " (missing)"), () => exists ? preview?.Invoke(file) : null));
            }
            picker.Show(choices, current);
        }

        async Task Change(string busy, Func<Task<string?>> value)
        {
            picker.IsEnabled = false;
            row.Description = busy;
            try { ModPresets.Set(Settings.Mods, slot, await value()); }
            catch (Exception ex)
            {
                Logger.Write(ex, $"{title} could not be changed");
                Ui.Warn($"{title} could not be changed:\n\n{ex.Message}");
            }
            row.Description = description;
            picker.IsEnabled = true;
            Fill();
            _showEra?.Invoke();
        }

        async void Browse()
        {
            var dlg = new OpenFileDialog { Title = title, Filter = filter };
            if (dlg.ShowDialog() == true) await Change("Adding...", () => Task.Run<string?>(() => ModPresets.AddFile(slot, dlg.FileName)));
        }

        picker.Chosen += async value =>
        {
            int at = Array.FindIndex(builtIn, b => b.Value == value);
            if (slot != ModPresets.Emoji || value is null || at < 0) { await Change(description, () => Task.FromResult(value)); return; }
            await Change("Downloading...", async () =>
            {
                await ModPresets.DownloadEmojiAsync(value);
                if (builtIn[at].Picture is null) builtIn[at] = new(value, builtIn[at].Label, () => Pictures.Emoji(Path.Combine(Paths.PresetFiles, value))); // now it has a picture
                return value;
            });
        };
        Refresh += () => { if (picker.IsEnabled) Fill(); };
        Fill();
        return row;
    }

    private async void ChooseSky()
    {
        var dlg = new OpenFileDialog { Title = "Choose the six sides", Filter = Images, Multiselect = true };
        if (dlg.ShowDialog() != true) return;
        var sides = ModPresets.SkySides.ToDictionary(s => s,
            s => dlg.FileNames.FirstOrDefault(f => Path.GetFileNameWithoutExtension(f).EndsWith(s, StringComparison.OrdinalIgnoreCase)));
        var missing = sides.Where(s => s.Value is null).Select(s => s.Key).ToList();
        if (missing.Count > 0) { Ui.Warn($"No picture has a name that ends in: {string.Join(", ", missing)}"); return; }
        IsEnabled = false;
        try
        {
            var files = await Task.Run(() => sides.ToDictionary(s => s.Key, s => ModPresets.AddFile(ModPresets.Sky(s.Key), s.Value!)));
            foreach (var (side, file) in files) ModPresets.Set(Settings.Mods, ModPresets.Sky(side), file);
        }
        catch (Exception ex)
        {
            Logger.Write(ex, "Skybox could not be changed");
            Ui.Warn($"The skybox could not be changed:\n\n{ex.Message}");
        }
        finally { IsEnabled = true; Refresh?.Invoke(); }
    }

    private void ResetSky()
    {
        foreach (var side in ModPresets.SkySides) ModPresets.Set(Settings.Mods, ModPresets.Sky(side), null);
        Refresh?.Invoke();
    }
}
