using System.Windows;
using System.Windows.Controls;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class EnginePage : SettingsPage
{
    public override string Title => "Engine";
    public override string Glyph => "\uE9F5";

    private readonly FlagEditor _editor;
    private readonly List<(EnginePreset Preset, FrameworkElement Control)> _controls = new();
    private bool _refreshing;

    public EnginePage(Settings settings) : base(settings, "Graphics and screen settings for the Roblox Player. Roblox Studio is never changed.")
    {
        _editor = new FlagEditor(settings, Refresh);

        Section("Quick setup");
        Row("Older PC", "Lowest textures, no edge smoothing and no grass. Your other settings stay the same.", Ui.Button("Use", () =>
        {
            _editor.Remember();
            foreach (var (id, option) in EnginePresets.OlderPc) EnginePresets.All.First(p => p.Id == id).Set(Settings.FastFlags, option);
            Refresh();
        }), "low end laptop performance fps preset");
        Row("Frame rate and transparency", "Change these inside Roblox: Esc, then Settings. The frame rate limit goes up to 240.", null, "fps unlocker cap reduced motion");

        foreach (var group in EnginePresets.All.Where(p => p.Supported).GroupBy(p => p.Section))
        {
            Section(group.Key);
            foreach (var p in group) AddPreset(p);
        }

        var gone = EnginePresets.All.Where(p => !p.Supported).ToList();
        if (gone.Count > 0)
        {
            Section("Not possible right now", "Roblox only accepts FastFlags from its own list, and these are not on it. If Roblox allows them again, an updated list brings them back.");
            foreach (var p in gone) Row(p.Title, p.Description, Ui.Muted("Ignored by Roblox"), p.Keywords);
        }

        Section("FastFlags", FlagCatalog.Checked.Length > 0
            ? $"Every flag Mimistrap writes, including the settings above. Compared with Roblox's accepted list from {FlagCatalog.Checked}."
            : "Every flag Mimistrap writes, including the settings above.");
        Row("Import, export and edit", "Import a file or paste JSON. You see every change before it is saved, and you can undo it.",
            Ui.Button("Reset all flags", ResetAll), "fastflag json import export preset editor fflag clear");
        Add(_editor);
        Refresh();
    }

    public override void OnShown() => Refresh();
    public override void CommitEdits() => _editor.Commit();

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
        Row(p.Title, p.Description, control, p.Keywords + " " + string.Join(' ', p.Options.Select(o => o.Label)));
    }

    private void Set(EnginePreset p, int option)
    {
        if (_refreshing) return;
        _editor.Remember();
        p.Set(Settings.FastFlags, option);
        _editor.Reload();
    }

    /// <summary>Flags are the only stored state, so the switches always show what will really be written.</summary>
    private void Refresh()
    {
        _refreshing = true;
        foreach (var (p, c) in _controls)
        {
            var i = p.Current(Settings.FastFlags);
            if (c is CheckBox box) box.IsChecked = i == 1;
            else if (c is ComboBox combo) combo.SelectedIndex = i; // -1 shows empty: set by hand to another value
        }
        _refreshing = false;
        _editor.Reload();
    }

    private void ResetAll()
    {
        if (Settings.FastFlags.Count == 0 || !Ui.Confirm($"Remove all {Settings.FastFlags.Count} FastFlags? You can press Undo afterwards.")) return;
        _editor.Remember();
        Settings.FastFlags.Clear();
        Refresh();
    }
}
