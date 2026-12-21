using System.Windows;
using System.Windows.Controls;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

/// <summary>A page with settings that are stored as FastFlags. The flags are the only state, so rows always show what will be written.</summary>
public abstract class PresetPage : SettingsPage
{
    protected FlagEditor Editor { get; }
    private readonly List<(EnginePreset Preset, FrameworkElement Control)> _controls = new();
    private bool _refreshing;

    protected PresetPage(Settings settings, FlagEditor editor, string subtitle) : base(settings, subtitle) => Editor = editor;

    protected void AddPresets(string section)
    {
        foreach (var p in EnginePresets.All.Where(p => p.Section == section)) AddPreset(p);
    }

    private void AddPreset(EnginePreset p)
    {
        FrameworkElement control;
        if (p.IsSwitch)
        {
            var box = new CheckBox { Style = (Style)Application.Current.Resources["Switch"] };
            box.Checked += (_, _) => Set(p, 1);
            box.Unchecked += (_, _) => Set(p, 0);
            control = box;
        }
        else
        {
            var combo = new ComboBox { MinWidth = 190, ItemsSource = p.Options.Select(o => o.Label).ToList() };
            combo.SelectionChanged += (_, _) => { if (combo.SelectedIndex >= 0) Set(p, combo.SelectedIndex); };
            control = combo;
        }
        _controls.Add((p, control));
        Row(p.Title, p.Supported ? p.Description : $"{p.Description} Needs Fleasion.", control,
            p.Keywords + " " + string.Join(' ', p.Options.Select(o => o.Label)));
    }

    private void Set(EnginePreset p, int option)
    {
        if (_refreshing) return;
        Editor.Remember();
        p.Set(Settings.FastFlags, option);
    }

    public override void OnShown()
    {
        _refreshing = true;
        foreach (var (p, c) in _controls)
        {
            var i = p.Current(Settings.FastFlags);
            if (c is CheckBox box) box.IsChecked = i == 1;
            else if (c is ComboBox combo) combo.SelectedIndex = i; // -1 shows empty: set by hand to another value
        }
        _refreshing = false;
    }
}

public class GraphicsPage : PresetPage
{
    public override string Title => "Graphics";
    public override string Group => "Game";
    public override string Glyph => "\uE7F4";

    public GraphicsPage(Settings settings, FlagEditor editor) : base(settings, editor, "How Roblox looks and how fast it runs. Roblox Studio is never changed.")
    {
        Section("Quick setup");
        Row("Older PC", "Lowest quality, no edge smoothing, no grass and no terrain detail. The last one needs Fleasion.", Ui.Button("Use", () =>
        {
            Editor.Remember();
            foreach (var (id, option) in EnginePresets.OlderPc) EnginePresets.All.First(p => p.Id == id).Set(Settings.FastFlags, option);
            OnShown();
        }), "low end laptop performance fps preset");
        Row("Frame rate", "The limit is on the Roblox settings page.", Ui.Button("Open", () => (Window.GetWindow(this) as MainWindow)?.GoToPage("Roblox settings")), "fps unlocker cap");
        Section("Picture");
        AddPresets("Graphics");
        Row("Lighting, shadows and effects", "Roblox deleted the flags for choosing the lighting and for turning off shadows and post-processing. A low graphics quality still turns most of it off.", null, "voxel shadow map future post processing bloom texture");
    }
}

public class RobloxWindowPage : PresetPage
{
    public override string Title => "Roblox window";
    public override string Group => "Look";
    public override string Glyph => "\uE737";

    public RobloxWindowPage(Settings settings, FlagEditor editor) : base(settings, editor, "The title, icon and fullscreen behaviour of the game window.")
    {
        Section("Title and icon");
        Toggle("Show the game name in the title", "\"Roblox - Game name\" while you are in a game, and plain \"Roblox\" otherwise.",
            () => Settings.GameNameInTitle, v => Settings.GameNameInTitle = v, "taskbar");
        Toggle("Use the game icon", "Changes both the window and taskbar icon while you are in a game.",
            () => Settings.GameIconOnWindow, v => Settings.GameIconOnWindow = v, "taskbar");
        Section("Screen");
        AddPresets("Screen");
        Toggle("Borderless fullscreen", "Fills the screen without real fullscreen, so switching to other windows is instant. Don't press F11 with it.",
            () => Settings.Borderless, v => Settings.Borderless = v, "windowed alt tab");
    }
}

public class FlagsPage : SettingsPage
{
    public override string Title => "FastFlags";
    public override string Group => "Game";
    public override string Glyph => "\uE7C1";

    private readonly FlagEditor _editor;

    public FlagsPage(Settings settings, FlagEditor editor) : base(settings, "Every flag that is set, including the ones from Graphics and Roblox window.")
    {
        _editor = editor;
        Row("Where flags go", "Flags on Roblox's own list go straight to Roblox. All others are passed on through Fleasion, so they need Fleasion to be on.",
            Ui.Button("Reset all flags", ResetAll), "fastflag json import export preset editor fflag clear fleasion allowlist");
        System.Windows.Automation.AutomationProperties.SetName(_profiles, "Profiles");
        Row("Profiles", "Save the flags below under a name and switch between sets later. Type a new name to save another one.",
            Ui.Across(_profiles, Ui.Button("Load", LoadProfile), Ui.Button("Save", SaveProfile), Ui.Button("Delete", DeleteProfile)), "set switch preset save");
        Add(editor);
        ShowProfiles("");
    }

    private readonly ComboBox _profiles = new() { MinWidth = 170, IsEditable = true };
    private FlagProfile? Chosen => Settings.FlagProfiles.FirstOrDefault(p => p.Name.Equals(_profiles.Text.Trim(), StringComparison.OrdinalIgnoreCase));

    private void ShowProfiles(string text)
    {
        _profiles.ItemsSource = Settings.FlagProfiles.Select(p => p.Name).Order(StringComparer.OrdinalIgnoreCase).ToList();
        _profiles.Text = text;
    }

    private void LoadProfile()
    {
        if (Chosen is not { } p) { Ui.Warn("Choose a saved profile first."); return; }
        Ui.Try(() =>
        {
            var flags = new System.Text.Json.Nodes.JsonObject();
            FlagImport.Read(p.Flags, flags).ApplyTo(flags);
            _editor.Remember();
            Settings.FastFlags = flags;
            _editor.Reload();
        });
    }

    private void SaveProfile()
    {
        var name = _profiles.Text.Trim();
        if (name.Length == 0) { Ui.Warn("Type a name for the profile first."); return; }
        _editor.Commit();
        var flags = Settings.FastFlags.ToJsonString();
        if (Chosen is { } p)
        {
            if (p.Flags != flags && !Ui.Confirm($"Replace the profile \"{p.Name}\" with the flags below?")) return;
            p.Flags = flags;
        }
        else Settings.FlagProfiles.Add(new FlagProfile { Name = name, Flags = flags });
        ShowProfiles(name);
    }

    private void DeleteProfile()
    {
        if (Chosen is not { } p) { Ui.Warn("Choose a saved profile first."); return; }
        if (!Ui.Confirm($"Delete the profile \"{p.Name}\"? The flags below stay as they are.")) return;
        Settings.FlagProfiles.Remove(p);
        ShowProfiles("");
    }

    public override void OnShown() => _editor.Reload();
    public override void CommitEdits() => _editor.Commit();

    private void ResetAll()
    {
        if (Settings.FastFlags.Count == 0 || !Ui.Confirm($"Remove all {Settings.FastFlags.Count} FastFlags? You can press Undo afterwards.")) return;
        _editor.Remember();
        Settings.FastFlags.Clear();
        _editor.Reload();
    }
}
