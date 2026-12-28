using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class ShadersPage : SettingsPage
{
    public override string Title => "ReShade";
    public override string Group => "Roblox";
    public override string Glyph => "\uE706";

    private readonly SettingRow _state, _menuRow, _version, _patchedRow, _presetRow, _speedRow, _presetsRow, _aboutRow;
    private readonly Button _install, _remove, _openMenu, _switch, _own, _github;
    private readonly CheckBox _on, _menu, _patched;
    private readonly ComboBox _preset = new() { MinWidth = 230 }, _menuKey = Keys(), _switchKey = Keys();
    private bool _busy, _filling;

    private bool Official => Settings.ShadersVersion == "Official";
    private static ComboBox Keys() => new() { MinWidth = 120 };

    public ShadersPage(Settings settings) : base(settings, "RoShade is back: its presets and its menu, in one click. BlimpShade loads real ReShade inside Roblox, with real depth for reflections, shadows and depth of field. The official Unishade draws over a copy of the game instead.")
    {
        Section("ReShade");
        _on = new CheckBox { Style = (System.Windows.Style)Application.Current.Resources["Switch"], IsChecked = Settings.ShadersEnabled };
        _on.Click += (_, _) => Settings.ShadersEnabled = _on.IsChecked == true;
        Row("Use shaders", "They start and close together with Roblox.", _on, "autostart enable disable turn off start with roblox");
        _install = Ui.Button("Install", () => _ = InstallAsync(), accent: true);
        _remove = Ui.Button("Uninstall", Remove);
        _state = Row("Shaders", "", Ui.Across(_install, _remove), "reshade rishade unishade blimpshade luminex download update setup remove delete repair");
        _version = Choice("Version", "", [("Mimi", "BlimpShade"), ("Official", "Official Unishade")],
            () => Settings.ShadersVersion, v => { Settings.ShadersVersion = v; OnShown(); }, "unishade blimpshade luminex official source")
            .Help("BlimpShade loads ReShade inside Roblox and needs a patched Roblox build (a Hyperion-emulating executor such as Volt or Xeno). It uses real depth, so glossy reflections, ambient occlusion and depth of field work. Official Unishade is the separate app that draws a copy of the game on top; it needs no patched Roblox.");

        _patched = new CheckBox { Style = (System.Windows.Style)Application.Current.Resources["Switch"] };
        _patched.Click += (_, _) => TogglePatched();
        _patchedRow = Row("My Roblox is patched", "", _patched, "patched executor hyperion volt xeno modified modded bypass accept confirm update");

        Section("In the game", "The keys work while Roblox is in front. A new key counts from the next time the shaders start.");
        _openMenu = Ui.Button("Open now", () => Ui.Try(() =>
        {
            if (Official) Shaders.OpenMenu(); else BlimpShade.OpenMenu(Settings);
        }));
        Row("Shader menu", "Change presets and effects live.", Ui.Across(_openMenu, _menuKey), "menu key overlay home open adjust hotkey");
        _switch = Ui.Button("Switch now", () => Ui.Try(() =>
        {
            if (Official) Shaders.Switch(); else BlimpShade.Switch(Settings);
        }));
        Row("Shaders on and off", "See the game with and without them.", Ui.Across(_switch, _switchKey), "toggle key disable hotkey");
        Fill(_menuKey, k => SetKey(menu: true, k));
        Fill(_switchKey, k => SetKey(menu: false, k));
        _menu = new CheckBox { Style = (System.Windows.Style)Application.Current.Resources["Switch"] };
        _menu.Click += (_, _) => Ui.Try(() => Shaders.RoShadeMenu = _menu.IsChecked == true);
        _menuRow = Row("RoShade menu", "", _menu, "look style theme blue");

        Section("Preset");
        _preset.SelectionChanged += (_, _) => { if (!_filling && _preset.SelectedItem is string p) Ui.Try(() => Shaders.Preset = p); };
        _presetRow = Row("Preset for Roblox", "Glossy and Very Glossy add reflections on the floor and shadows in corners. High has the same colours and glow without them, and is the fastest.", _preset, "ini effect look");
        _speedRow = Choice("Picture or speed", "", [("Best", "Best picture"), ("Balanced", "Balanced"), ("Fast", "Fastest")], () => Shaders.Speed, v => { if (!_filling) Ui.Try(() => Shaders.Speed = v); }, "stutter lag fps performance smooth slow")
            .Help("Fastest makes the effects a little less sharp and shows every second picture on a fast screen. Counts from the next time the shaders start.");
        Choice("Frame rate limit with shaders", "", [("-1", "Matched to your screen"), ("60", "60"), ("90", "90"), ("120", "120"), ("144", "144"), ("0", "No limit")],
            () => Settings.ShadersFrameLimit.ToString(), v => Settings.ShadersFrameLimit = int.Parse(v), "fps cap framerate stutter smooth lag")
            .Help("Roblox and the shaders share your graphics card. Without a limit Roblox takes all of it, and the picture stutters although Roblox shows a high number. Matched to your screen shows every frame equally long, for example 72 on a 144 Hz screen. Go lower if it still stutters. Your own limit comes back when Roblox closes. Counts from the next start of Roblox.");
        _presetsRow = Row("Your own presets", "", Ui.Across(Ui.Button("Add preset", AddPreset), Ui.Button("Open folder", OpenPresetFolder)), "import ini depth");

        Section("About");
        _own = Ui.Button("Open", () => Ui.Try(() =>
        {
            if (Official) Shaders.Start(minimized: false);
            else { Directory.CreateDirectory(BlimpShade.Folder); Ui.Open(BlimpShade.Folder); }
        }));
        _github = Ui.Button("GitHub", () => Ui.Open("https://github.com/" + (Official ? Shaders.Repo : BlimpShade.Repo)));
        _aboutRow = Row("Made with BlimpShade, Unishade and ReShade", "",
            Ui.Across(_own, _github, Ui.Button("ReShade licence", () => Ui.Open("https://github.com/crosire/reshade/blob/main/LICENSE.md"))), "credits license");
    }

    private void SetKey(bool menu, string key)
    {
        if (Official)
        {
            if (menu) Shaders.MenuKey = key; else Shaders.SwitchKey = key;
            return;
        }
        var other = menu ? Settings.BlimpShadeSwitchKey : Settings.BlimpShadeMenuKey;
        if (key == other) throw new InvalidOperationException($"{key} already does the other thing. Pick another key.");
        if (menu) Settings.BlimpShadeMenuKey = key; else Settings.BlimpShadeSwitchKey = key;
        BlimpShade.ApplyKeys(Settings);
    }

    private void TogglePatched()
    {
        if (_patched.IsChecked == true)
        {
            if (!Ui.Confirm(
                    "Only turn this on if the Roblox build you use is already patched by a Hyperion-emulating executor (for example Volt or Xeno).\n\n" +
                    "Blimpstrap cannot detect whether Roblox is patched. BlimpShade will be injected into Roblox when it starts. " +
                    "After every Roblox update this turns off again, so an unpatched build is not touched until you confirm it again."))
            {
                _patched.IsChecked = false;
                return;
            }
            Settings.ShadersPatched = true;
            var state = State.Load();
            state.BlimpShadePatchedVersion = null; // the next launch records the build it was accepted for
            state.Save();
        }
        else Settings.ShadersPatched = false;
        OnShown();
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
        bool official = Official;
        bool ready = official ? Shaders.IsInstalled && Shaders.InstalledVersion == "Official" : BlimpShade.IsInstalled;
        _state.Description = !ready
            ? official ? "Not installed. One click downloads everything." : "Not installed. One click unpacks BlimpShade and all RoShade presets, shaders and textures."
            : "Installed.";
        _install.Content = !ready ? "Install" : "Repair";
        _install.IsEnabled = true;
        _remove.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
        _remove.IsEnabled = true;
        _version.Control!.IsEnabled = true;
        _on.IsEnabled = _preset.IsEnabled = _menuKey.IsEnabled = _switchKey.IsEnabled = _own.IsEnabled = _openMenu.IsEnabled = _switch.IsEnabled = ready;
        _menu.IsEnabled = ready && official;
        _speedRow.Control!.IsEnabled = ready && official;
        _menu.IsChecked = official && (!ready || Shaders.RoShadeMenu);

        _patchedRow.Shown = !official;
        _patched.IsEnabled = BlimpShade.IsInstalled;
        _patched.IsChecked = Settings.ShadersPatched;
        var state = State.Load();
        bool updated = state.BlimpShadePatchedVersion is { } accepted && state.InstalledVersionGuid is { } installed
            && !accepted.Equals(installed, StringComparison.OrdinalIgnoreCase);
        _patchedRow.Description = !BlimpShade.IsInstalled
            ? "Install BlimpShade first."
            : updated && !Settings.ShadersPatched
                ? "Roblox updated since you last confirmed it. Turn this on again once the new Roblox build is patched."
                : "Blimpstrap cannot detect a patched Roblox. Turn this on only if your installed Roblox is patched by a Hyperion-emulating executor (for example Volt or Xeno). BlimpShade is injected when Roblox starts. Every Roblox update switches this off so an unpatched build is never touched.";

        _menuRow.Shown = official;
        _menuRow.Description = official ? "ReShade's own menu with RoShade's real colours and font. Off gives you Unishade's simpler menu. Applies the next time the shaders start." : "";
        _presetRow.Shown = _speedRow.Shown = official;
        _speedRow.Shown = official;
        _presetsRow.Description = official
            ? "Any normal ReShade preset file (.ini). Depth is estimated from the picture, so depth effects work but are less exact and cost the most."
            : "Any normal ReShade preset file (.ini). They appear in the ReShade menu in the game; BlimpShade has real depth, so depth effects work as intended.";
        _aboutRow.Description = official
            ? "Unishade (MIT) draws the overlay, ReShade (BSD 3-Clause) runs the effects. Both come from their official pages. By installing you accept their licences."
            : "BlimpShade is based on Luminex Shaders (MIT). ReShade (BSD 3-Clause) runs the effects. The RoShade presets, shaders and textures keep the licences of their authors.";
        _own.Content = official ? "Open Unishade" : "Open BlimpShade";

        _filling = true;
        _preset.ItemsSource = official ? Shaders.Presets() : BlimpShade.Presets();
        _preset.SelectedItem = official ? Shaders.Preset : null;
        ((ComboBox)_speedRow.Control!).SelectedIndex = Array.IndexOf(["Best", "Balanced", "Fast"], Shaders.Speed);
        Show(_menuKey, official ? Shaders.MenuKey : BlimpShade.KeyNameFromData(BlimpShade.ReadKeyData("KeyOverlay", Settings.BlimpShadeMenuKey)) ?? Settings.BlimpShadeMenuKey);
        Show(_switchKey, official ? Shaders.SwitchKey : BlimpShade.KeyNameFromData(BlimpShade.ReadKeyData("KeyEffects", Settings.BlimpShadeSwitchKey)) ?? Settings.BlimpShadeSwitchKey);
        _filling = false;
    }

    private async Task InstallAsync()
    {
        bool official = Official;
        bool first = official ? !(Shaders.IsInstalled && Shaders.InstalledVersion == "Official") : !BlimpShade.IsInstalled;
        _busy = true;
        _install.IsEnabled = _remove.IsEnabled = _version.Control!.IsEnabled = false;
        string? error = null;
        try
        {
            if (official)
                await Shaders.InstallAsync(s => Dispatcher.BeginInvoke(() => { if (_busy) _state.Description = s; }), official: true);
            else
            {
                _state.Description = "Unpacking BlimpShade and RoShade...";
                await Task.Run(() => BlimpShade.Install(Settings));
            }
        }
        catch (Exception ex) { Logger.Write(ex, "Shader install failed"); error = ex.Message; }
        _busy = false;
        if (error is null && first) _on.IsChecked = Settings.ShadersEnabled = true; // that is what the button was pressed for
        OnShown();
        if (error is not null) Ui.Warn($"The shaders could not be installed:\n\n{error}");
    }

    private void Remove()
    {
        string what = Official ? "Unishade and its files" : "BlimpShade and its bundled files";
        if (!Ui.Confirm($"Uninstall {what}? Your presets stay.")) return;
        Ui.Try(() =>
        {
            if (Official) Shaders.Uninstall(); else BlimpShade.Uninstall();
            _on.IsChecked = Settings.ShadersEnabled = false;
        });
        OnShown();
    }

    private void AddPreset()
    {
        var dlg = new OpenFileDialog { Title = "Add a ReShade preset", Filter = "ReShade presets (*.ini)|*.ini" };
        if (dlg.ShowDialog() != true) return;
        Ui.Try(() =>
        {
            if (Official) Shaders.Preset = Shaders.AddPreset(dlg.FileName);
            else BlimpShade.AddPreset(dlg.FileName);
            OnShown();
        });
    }

    private void OpenPresetFolder()
    {
        Ui.Try(() =>
        {
            var folder = Official ? Shaders.PresetFolder : BlimpShade.PresetFolder;
            Directory.CreateDirectory(folder);
            Ui.Open(folder);
        });
    }
}
