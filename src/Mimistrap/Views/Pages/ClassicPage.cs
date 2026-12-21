using System.Windows.Controls;
using Microsoft.Win32;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class ClassicPage : PresetPage
{
    public override string Title => "Mods";
    public override string Group => "Main";
    public override string Glyph => "\uE90F";

    private const string Images = "Pictures (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp";
    private static readonly Dictionary<string, string> SideNames = new()
        { ["bk"] = "Back", ["dn"] = "Down", ["ft"] = "Front", ["lf"] = "Left", ["rt"] = "Right", ["up"] = "Up" };
    private event Action? Refresh;

    public ClassicPage(Settings settings, FlagEditor editor) : base(settings, editor, "Bring back older menus, sounds and looks, or use your own. Default always gives you Roblox's own.")
    {
        Link("Mod packs", "Textures, sounds and fonts from a ZIP file or folder.", "Mod packs", "import textures custom");
        Section("Menus", "The oldest versions that are still inside today's Roblox. Menus from before 2020 are gone from it.");
        AddPresets("Classic menus");

        Section("Mouse cursor");
        Pick("Cursor", "Your own picture should be a PNG of 64 x 64 pixels.", ModPresets.Cursor,
            [("2013", "2013"), ("2006", "2006")], "PNG pictures (*.png)|*.png", "mouse pointer arrow old");

        Section("Sounds");
        Pick("Death sound", "Default is the classic \"oof\". Games can use a sound of their own.", ModPresets.DeathSound,
            [], "OGG sounds (*.ogg)|*.ogg", "oof ouch reset");
        Pick("Character sounds", "Old walk, jump and get up sounds. Falling, landing and swimming are silent, as they used to be.", ModPresets.CharacterSounds,
            [("old", "Old")], null, "footsteps jump walk swim");

        Section("Text");
        var font = new FontPicker(Settings.Mods);
        Row("Font", "Replaces every Roblox font. Fonts that a game uploaded itself stay.", font, "typeface ttf otf installed preview custom");
        Refresh += font.Refresh;
        Pick("Emoji", "The Windows sets are downloaded once, from GitHub.", ModPresets.Emoji,
            [("windows11.ttf", "Windows 11"), ("windows10.ttf", "Windows 10"), ("windows8.ttf", "Windows 8")], "Fonts (*.ttf)|*.ttf", "emoticon smiley");

        Section("Avatar editor");
        Pick("Background", "The room behind your avatar in the Roblox app.", ModPresets.AvatarBackground, [("old", "Old")], null, "avatar editor");

        Section("Skybox", "Used in games that have no sky of their own. Pictures are resized to 1024 x 1024.");
        Row("All six sides", "Pick six pictures with names that end in bk, dn, ft, lf, rt and up.",
            Ui.Across(Ui.Button("Choose files", ChooseSky), Ui.Button("Default", ResetSky)), "sky background space clouds");
        foreach (var side in ModPresets.SkySides)
            Pick(SideNames[side], "", ModPresets.Sky(side), [], Images, "sky skybox " + side);
    }

    public override void OnShown() { base.OnShown(); Refresh?.Invoke(); }

    /// <summary>Drop-down with Default, the built-in choices, the user's current file, and a way to choose a file.</summary>
    /// <param name="filter">Null when own files make no sense for this slot.</param>
    private void Pick(string title, string description, string slot, (string Value, string Label)[] builtIn, string? filter, string keywords)
    {
        const string browse = "Choose a file...";
        var combo = new ComboBox { MinWidth = 190, MaxWidth = 260 };
        var row = Row(title, description, combo, keywords + " " + string.Join(' ', builtIn.Select(b => b.Label)));
        var values = new List<string?>();
        bool filling = false;

        void Fill()
        {
            filling = true;
            var current = Settings.Mods.Presets.GetValueOrDefault(slot);
            var options = new List<(string? Value, string Label)> { (null, "Default") };
            options.AddRange(builtIn.Select(b => ((string?)b.Value, b.Label)));
            if (current is not null && options.All(o => o.Value != current))
                options.Add((current, ModPresets.DisplayName(current) + (File.Exists(Path.Combine(Paths.PresetFiles, current)) ? "" : " (missing)")));
            if (filter is not null) options.Add((browse, browse));
            values = options.Select(o => o.Value).ToList();
            combo.ItemsSource = options.Select(o => o.Label).ToList();
            combo.SelectedIndex = values.IndexOf(current);
            filling = false;
        }

        combo.SelectionChanged += async (_, _) =>
        {
            if (filling || combo.SelectedIndex < 0) return;
            var value = values[combo.SelectedIndex];
            combo.IsEnabled = false;
            try
            {
                if (value == browse)
                {
                    var dlg = new OpenFileDialog { Title = title, Filter = filter };
                    if (dlg.ShowDialog() != true) return;
                    row.Description = "Adding...";
                    value = await Task.Run(() => ModPresets.AddFile(slot, dlg.FileName));
                }
                else if (slot == ModPresets.Emoji && builtIn.Any(b => b.Value == value))
                {
                    row.Description = "Downloading...";
                    await ModPresets.DownloadEmojiAsync(value!);
                }
                ModPresets.Set(Settings.Mods, slot, value);
            }
            catch (Exception ex)
            {
                Logger.Write(ex, $"{title} could not be changed");
                Ui.Warn($"{title} could not be changed:\n\n{ex.Message}");
            }
            finally
            {
                row.Description = description;
                combo.IsEnabled = true;
                Fill();
            }
        };
        Refresh += () => { if (combo.IsEnabled) Fill(); };
        Fill();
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
