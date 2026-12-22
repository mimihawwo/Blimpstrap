using System.Windows.Controls;
using Microsoft.Win32;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class ShadersPage : SettingsPage
{
    public override string Title => "ReShade";
    public override string Group => "Roblox";
    public override string Glyph => "\uE706";

    private readonly SettingRow _state, _menuRow, _version, _speed;
    private readonly Button _install, _remove, _openMenu, _switch, _own;
    private readonly CheckBox _on, _menu;
    private readonly ComboBox _preset = new() { MinWidth = 230 }, _menuKey = Keys(), _switchKey = Keys();
    private bool _busy, _filling;

    private static ComboBox Keys() => new() { MinWidth = 120 };

    public ShadersPage(Settings settings) : base(settings, "RoShade is back: its presets and its menu, in one click. Bloom, colours, sharpening and more. This is not native ReShade, because Roblox's anti-cheat blocks that. It draws a copy of the game with effects on top of it.")
    {
        Section("ReShade");
        _on = new CheckBox { Style = (System.Windows.Style)System.Windows.Application.Current.Resources["Switch"], IsChecked = Settings.ShadersEnabled };
        _on.Click += (_, _) => Settings.ShadersEnabled = _on.IsChecked == true;
        Row("Use shaders", "They start and close together with Roblox.", _on, "autostart enable disable turn off start with roblox");
        _install = Ui.Button("Install", () => _ = InstallAsync(), accent: true);
        _remove = Ui.Button("Uninstall", Remove);
        _state = Row("Shaders", "", Ui.Across(_install, _remove), "reshade rishade unishade download update setup remove delete repair");
        _version = Choice("Version", "", [("Mimi", "Mimi's version"), ("Official", "Official Unishade")],
            () => Settings.ShadersVersion, v => { Settings.ShadersVersion = v; OnShown(); }, "unishade official source")
            .Help("Both use the same shaders. In Mimi's version the menu key opens ReShade's own menu, like RoShade did. The official one is Unishade just as its makers publish it, always the newest, with their simpler menu.");

        Section("In the game", "The keys work while Roblox is in front. A new key counts from the next time the shaders start.");
        _openMenu = Ui.Button("Open now", () => Ui.Try(Shaders.OpenMenu));
        Row("Shader menu", "Change presets and effects live.", Ui.Across(_openMenu, _menuKey), "menu key overlay home open adjust hotkey");
        _switch = Ui.Button("Switch now", () => Ui.Try(Shaders.Switch));
        Row("Shaders on and off", "See the game with and without them.", Ui.Across(_switch, _switchKey), "toggle key disable hotkey");
        Fill(_menuKey, k => Shaders.MenuKey = k);
        Fill(_switchKey, k => Shaders.SwitchKey = k);
        _menu = new CheckBox { Style = (System.Windows.Style)System.Windows.Application.Current.Resources["Switch"] };
        _menu.Click += (_, _) => Ui.Try(() => Shaders.RoShadeMenu = _menu.IsChecked == true);
        _menuRow = Row("RoShade menu", "", _menu, "look style theme blue");

        Section("Preset");
        _preset.SelectionChanged += (_, _) => { if (!_filling && _preset.SelectedItem is string p) Ui.Try(() => Shaders.Preset = p); };
        Row("Preset for Roblox", "Glossy and Very Glossy add reflections on the floor and shadows in corners. High has the same colours and glow without them, and is the fastest.", _preset, "ini effect look");
        _speed = Choice("Picture or speed", "", [("Best", "Best picture"), ("Balanced", "Balanced"), ("Fast", "Fastest")], () => Shaders.Speed, v => { if (!_filling) Ui.Try(() => Shaders.Speed = v); }, "stutter lag fps performance smooth slow")
            .Help("Fastest makes the effects a little less sharp and shows every second picture on a fast screen. Counts from the next time the shaders start.");
        Choice("Frame rate limit with shaders", "", [("-1", "Matched to your screen"), ("60", "60"), ("90", "90"), ("120", "120"), ("144", "144"), ("0", "No limit")],
            () => Settings.ShadersFrameLimit.ToString(), v => Settings.ShadersFrameLimit = int.Parse(v), "fps cap framerate stutter smooth lag")
            .Help("Roblox and the shaders share your graphics card. Without a limit Roblox takes all of it, and the picture stutters although Roblox shows a high number. Matched to your screen shows every frame equally long, for example 72 on a 144 Hz screen. Go lower if it still stutters. Your own limit comes back when Roblox closes. Counts from the next start of Roblox.");
        Row("Your own presets", "Any normal ReShade preset file (.ini). Depth is estimated from the picture, so depth effects work but are less exact and cost the most.",
            Ui.Across(Ui.Button("Add preset", AddPreset), Ui.Button("Open folder", () => Ui.Try(() => { Directory.CreateDirectory(Shaders.PresetFolder); Ui.Open(Shaders.PresetFolder); }))), "import ini depth");

        Section("About");
        _own = Ui.Button("Open Unishade", () => Ui.Try(() => Shaders.Start(minimized: false)));
        Row("Made with Unishade and ReShade", "Unishade (MIT) draws the overlay, ReShade (BSD 3-Clause) runs the effects. Both come from their official pages. By installing you accept their licences.",
            Ui.Across(_own, Ui.Button("GitHub", () => Ui.Open("https://github.com/" + Shaders.Repo)), Ui.Button("ReShade licence", () => Ui.Open("https://github.com/crosire/reshade/blob/main/LICENSE.md"))), "credits license");
    }

    private void Fill(ComboBox box, Action<string> set) => box.SelectionChanged += (_, _) =>
    {
        if (_filling || box.SelectedItem is not string key) return;
        Ui.Try(() => set(key));
        OnShown();
    };

    private static void Show(ComboBox box, string key)
    {
        box.ItemsSource = Shaders.Keys.Contains(key) ? Shaders.Keys : [.. Shaders.Keys, key]; // it can be set to others in Unishade
        box.SelectedItem = key;
    }

    public override void OnShown()
    {
        if (_busy) return;
        bool ready = Shaders.IsInstalled, other = ready && Shaders.InstalledVersion != Settings.ShadersVersion;
        bool official = ready ? Shaders.InstalledVersion == "Official" : Settings.ShadersVersion == "Official";
        _state.Description = !ready ? "Not installed. One click downloads everything." : other ? "The other version is installed. Press Change to switch." : "Installed.";
        _install.Content = !ready ? "Install" : other ? "Change" : "Repair";
        _install.IsEnabled = true;
        _remove.Visibility = ready ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        _remove.IsEnabled = true;
        _version.Control!.IsEnabled = true;
        _on.IsEnabled = _preset.IsEnabled = _menuKey.IsEnabled = _switchKey.IsEnabled = _own.IsEnabled = _openMenu.IsEnabled = _switch.IsEnabled = ready;
        _menu.IsEnabled = ready && !official;
        _speed.Control!.IsEnabled = ready;
        _menu.IsChecked = !official && (!ready || Shaders.RoShadeMenu);
        _menuRow.Description = official ? "Only in Mimi's version." : "ReShade's own menu with RoShade's real colours and font. Off gives you Unishade's simpler menu. Applies the next time the shaders start.";
        _filling = true;
        _preset.ItemsSource = Shaders.Presets();
        _preset.SelectedItem = Shaders.Preset;
        ((ComboBox)_speed.Control!).SelectedIndex = Array.IndexOf(["Best", "Balanced", "Fast"], Shaders.Speed);
        Show(_menuKey, Shaders.MenuKey);
        Show(_switchKey, Shaders.SwitchKey);
        _filling = false;
    }

    private async Task InstallAsync()
    {
        var first = !Shaders.IsInstalled;
        _busy = true;
        _install.IsEnabled = _remove.IsEnabled = _version.Control!.IsEnabled = false;
        string? error = null;
        bool official = Settings.ShadersVersion == "Official";
        try { await Shaders.InstallAsync(s => Dispatcher.BeginInvoke(() => { if (_busy) _state.Description = s; }), official); }
        catch (Exception ex) { Logger.Write(ex, "Shader install failed"); error = ex.Message; }
        _busy = false;
        if (error is null && first) _on.IsChecked = Settings.ShadersEnabled = true; // that is what the button was pressed for
        OnShown();
        if (error is not null) Ui.Warn($"The shaders could not be installed:\n\n{error}");
    }

    private void Remove()
    {
        if (!Ui.Confirm("Uninstall ReShade and its effects? Your presets stay.")) return;
        Ui.Try(() => { Shaders.Uninstall(); _on.IsChecked = Settings.ShadersEnabled = false; });
        OnShown();
    }

    private void AddPreset()
    {
        var dlg = new OpenFileDialog { Title = "Add a ReShade preset", Filter = "ReShade presets (*.ini)|*.ini" };
        if (dlg.ShowDialog() != true) return;
        Ui.Try(() => { Shaders.Preset = Shaders.AddPreset(dlg.FileName); OnShown(); });
    }
}
