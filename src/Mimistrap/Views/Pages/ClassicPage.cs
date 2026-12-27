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

    /// <summary>Names and pictures for the options of the "Classic menus" presets, in their order.</summary>
    public static readonly Dictionary<string, (string Title, (string Label, string Picture)[] Options)> Menus = new()
    {
        ["old-menu"] = ("Escape menu", [(Own, "esc-current"), ("2020 side menu", "esc-2020"), ("2023 menu", "esc-2023")]),
        ["old-topbar"] = ("Top bar", [(Own, "topbar-new"), ("2020 top bar", "topbar-old")]),
        ["old-leaderboard"] = ("Leaderboard", [(Own, "leaderboard-new"), ("2020 to 2025", "leaderboard-old")]),
        ["old-chatbar"] = ("Chat bar", [(Own, "chat-new"), ("2022 chat bar", "chat-old")]),
        ["old-home"] = ("Home screen", [(Own, "home-new"), ("Older Home", "home-old")]),
        ["old-chat-tabs"] = ("Chat tabs", [(Own, ""), ("No Global tab", "")]),
        ["old-hurt"] = ("Red flash when hurt", [(Own, ""), ("Before 2026", "")]),
        ["old-inspect"] = ("Inspect window", [(Own, ""), ("2019 to 2025", "")]),
        ["old-shop"] = ("Shop button", [(Own, ""), ("Shop building", "")]),
        ["old-green"] = ("Play buttons", [(Own, ""), ("Green", "")]),
        ["old-backpack"] = ("Tool bar", [(Own, "backpack-new"), ("Numbered boxes", "backpack-old")]),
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
        Toggle("Old character sounds", "Walking and jumping sound like before 2014.",
            () => Settings.Mods.Presets.ContainsKey(ModPresets.CharacterSounds), v => ModPresets.Set(Settings.Mods, ModPresets.CharacterSounds, v ? "old" : null), "footsteps jump walk swim")
            .Help("Falling, landing and swimming are silent, as they were back then.");
        Pick("Emoji", "The emoji you see in Roblox.", ModPresets.Emoji,
            [new(null, Own, () => Pictures.Embedded("emoji-roblox")),
             new("windows11.ttf", "Windows 11", () => EmojiSet("windows11.ttf", 22000, int.MaxValue)),
             new("windows10.ttf", "Windows 10", () => EmojiSet("windows10.ttf", 10240, 22000)),
             new("windows8.ttf", "Windows 8", () => EmojiSet("windows8.ttf", 9200, 10240))],
            "Fonts (*.ttf)|*.ttf", "emoticon smiley type", Pictures.Emoji)
            .Help("The Windows emoji are downloaded once from GitHub when you choose them. Your own emoji font must be a TTF file.");

        Section("Old menus");
        Refresh += JoiningRow();
        Refresh += TopBarRow();
        var menus = EnginePresets.All.Where(p => p.Section == "Classic menus").ToList();
        var on = Ui.Button("Turn on", SetUpFleasion, accent: true);
        var needs = Row("The ones below need Fleasion", "", on, "fleasion locked");
        Refresh += () =>
        {
            needs.Shown = menus.Any(p => !p.Supported) && !FleasionReady;
            needs.Description = "Turn it on here and pick your menus. Blimpstrap does the rest" + (Fleasion.IsInstalled ? "." : ", and downloads it once (75 MB) when Roblox starts.");
        };
        foreach (var p in menus.Where(p => p.Id != "old-topbar")) AddMenu(p);

        Section("Miscellaneous");
        Pick("Menu font", "The letters in Roblox's menus and Home.", ModPresets.MenuFont,
            [new(null, Own, () => Pictures.Embedded("font-now")), new("2020", "2020 to 2024", () => Pictures.Embedded("font-2020")), new("2014", "2014 to 2020", () => Pictures.Embedded("font-2014"))],
            null, "text letters gotham montserrat source sans old builder")
            .Help("This works without Fleasion. A custom font below wins over it.");
        var font = new FontPicker(Settings.Mods);
        Row("Custom font", "Replaces the Roblox fonts.", font, "text typeface ttf otf installed preview custom")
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
            ModPresets.Set(Settings.Mods, ModPresets.Joining, style);
            if (Settings.FastFlags.ContainsKey(ModPresets.TiltFlag)) { Editor.Remember(); Settings.FastFlags.Remove(ModPresets.TiltFlag); }
            Fill();
        };
        Row("Joining screen", "What you see while a game loads.", picker, "old loading join 2015 2016 2017 2018 2019 2020 2021 2022 tilt " + string.Join(' ', choices.Select(c => c.Label)))
            .Help("Blimpstrap draws the old screens over the game window, with the name and picture of the game. They work without Fleasion.");
        Fill();
        return Fill;
    }

    private Action TopBarRow()
    {
        var picker = new PreviewPicker("Top bar");
        var preset = EnginePresets.All.First(p => p.Id == "old-topbar");
        void Fill() => picker.Show(
            [new(null, Own, () => Pictures.Embedded("topbar-new")),
             new("2020", "2020 to 2023" + (FleasionReady ? "" : " (needs Fleasion)"), () => Pictures.Embedded("topbar-old")),
             new("2015", "2015 to 2020" + (FleasionReady ? "" : " (needs Fleasion)"), () => Pictures.Embedded("topbar-2015"))],
            ModPresets.HasWideTopBar(Settings) ? "2015" : preset.Current(Settings.FastFlags) switch { 0 => null, 1 => "2020", _ => "custom" });
        picker.Chosen += choice =>
        {
            int flags = choice is null ? 0 : 1; // the one from 2015 is the one from 2020 with other pictures
            if (flags == 1 && !FleasionReady)
            {
                SetUpFleasion();
                if (!FleasionReady) { Fill(); return; }
            }
            if (preset.Current(Settings.FastFlags) != flags) { Editor.Remember(); preset.Set(Settings.FastFlags, flags); }
            ModPresets.Set(Settings.Mods, ModPresets.TopBar, choice == "2015" ? "2015" : null);
            Fill();
        };
        Row("Top bar", "The buttons at the top of a game.", picker, "old wide full width topbar unibar chrome hamburger 2015 2016 2017 2018 2019 2020 " + preset.Keywords)
            .Help(preset.Description + " The one from 2015 has the three lines instead of the logo, and Blimpstrap draws the dark strip behind the buttons. The strip shows whenever Roblox's bar does, but not in screenshots or recordings. Both need Fleasion.");
        Fill();
        return Fill;
    }

    private void AddMenu(EnginePreset p)
    {
        var (title, names) = Menus.GetValueOrDefault(p.Id, (p.Title, []));
        var picker = new PreviewPicker(title);
        var choices = p.Options.Select((o, i) => i < names.Length
            ? new PreviewChoice(i.ToString(), names[i].Label, () => Pictures.Embedded(names[i].Picture)) : new PreviewChoice(i.ToString(), o.Label)).ToList();
        if (p.Id == "old-menu") choices.Add(new("2015", "2015 to 2020 (drawn)", () => Pictures.Embedded("esc-2015"))); // over option 2, see GameOverlay
        void Fill()
        {
            var now = p.Current(Settings.FastFlags);
            picker.Show(choices, p.Id == "old-menu" && now == 2 && ModPresets.HasOldEscapeMenu(Settings) ? "2015" : now.ToString()); // -1 when the flags were set by hand
            picker.IsEnabled = p.Supported || FleasionReady || Screenshots.Active;
        }
        picker.Chosen += option =>
        {
            Editor.Remember();
            if (p.Id == "old-menu") ModPresets.Set(Settings.Mods, ModPresets.EscapeMenu, option == "2015" ? "2015" : null);
            p.Set(Settings.FastFlags, option == "2015" ? 2 : int.Parse(option!));
            // today's buttons would still open today's menu
            var bar = EnginePresets.All.First(b => b.Id == "old-topbar");
            if (p.Id == "old-menu" && option == "1" && bar.Current(Settings.FastFlags) == 0) { bar.Set(Settings.FastFlags, 1); Refresh?.Invoke(); }
            Fill();
        };
        Row(title, "", picker, $"{p.Title} {p.Keywords} old {string.Join(' ', choices.Select(c => c.Label))}")
            .Help(p.Description + (p.Id == "old-menu" ? " It brings the 2020 top bar with it, because today's buttons don't open it. The 2023 one is today's menu without its newest pages. The one from 2015 is drawn over it, with the same buttons in the same places. It only shows while Blimpstrap sees that menu on the screen, and it is not in screenshots or recordings." : "") + (p.Supported ? "" : " Needs Fleasion."));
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
