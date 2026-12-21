using System.Windows.Controls;
using Microsoft.Win32;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class ShadersPage : SettingsPage
{
    public override string Title => "ReShade";
    public override string Group => "Roblox";
    public override string Glyph => "\uE706";

    private readonly SettingRow _state;
    private readonly Button _install, _open;
    private readonly CheckBox _on, _menu;
    private readonly ComboBox _preset = new() { MinWidth = 230 };
    private bool _busy, _filling;

    public ShadersPage(Settings settings) : base(settings, "RoShade is back: its presets and its menu, in one click. Bloom, colours, sharpening and more. This is not native ReShade, because Roblox's anti-cheat blocks that. It draws a copy of the game with effects on top of it.")
    {
        Section("ReShade");
        _install = Ui.Button("Install", () => _ = InstallAsync(), accent: true);
        _open = Ui.Button("Open", () => Ui.Try(() => Shaders.Start(minimized: false)));
        _state = Row("Shaders", "", Ui.Across(_install, _open), "reshade rishade unishade download update setup");
        _on = new CheckBox { Style = (System.Windows.Style)System.Windows.Application.Current.Resources["Switch"], IsChecked = Settings.ShadersEnabled };
        _on.Click += (_, _) => Settings.ShadersEnabled = _on.IsChecked == true;
        Row("Start with Roblox", "Closes again when the last Roblox window closes.", _on, "autostart enable");

        Section("Preset");
        _preset.SelectionChanged += (_, _) => { if (!_filling && _preset.SelectedItem is string p) Ui.Try(() => Shaders.Preset = p); };
        Row("Preset for Roblox", "Low is the lightest. The two with depth are the heaviest. This is saved right away.", _preset, "ini effect look");
        Row("Your own presets", "Any normal ReShade preset file (.ini). Depth is estimated from the picture, so depth effects work but are less exact and cost the most.",
            Ui.Across(Ui.Button("Add preset", AddPreset), Ui.Button("Open folder", () => Ui.Try(() => { Directory.CreateDirectory(Shaders.PresetFolder); Ui.Open(Shaders.PresetFolder); }))), "import ini depth");

        Section("In the game");
        _menu = new CheckBox { Style = (System.Windows.Style)System.Windows.Application.Current.Resources["Switch"] };
        _menu.Click += (_, _) => Ui.Try(() => Shaders.RoShadeMenu = _menu.IsChecked == true);
        Row("RoShade menu", "ReShade's own menu in dark blue. Off gives you Unishade's simpler menu. Applies the next time the shaders start.", _menu, "look style theme blue");
        Row("Press Home", "Opens the shader menu over the game, where you change effects live. Shaders cost some frame rate.", null, "menu key overlay fullscreen");
        Row("Made with Unishade and ReShade", "Unishade (MIT) draws the overlay, ReShade (BSD 3-Clause) runs the effects. Both come from their official pages. By installing you accept their licences.",
            Ui.Across(Ui.Button("Unishade", () => Ui.Open("https://github.com/" + Shaders.Repo)), Ui.Button("ReShade licence", () => Ui.Open("https://github.com/crosire/reshade/blob/main/LICENSE.md"))), "credits license");
    }

    public override void OnShown()
    {
        if (_busy) return;
        var ready = Shaders.IsInstalled;
        _state.Description = ready ? "Installed." : "Not installed. One click downloads everything.";
        _install.Content = ready ? "Repair" : "Install";
        _install.IsEnabled = true;
        _open.IsEnabled = _on.IsEnabled = _menu.IsEnabled = _preset.IsEnabled = ready;
        _menu.IsChecked = !ready || Shaders.RoShadeMenu;
        _filling = true;
        _preset.ItemsSource = Shaders.Presets();
        _preset.SelectedItem = Shaders.Preset;
        _filling = false;
    }

    private async Task InstallAsync()
    {
        var first = !Shaders.IsInstalled;
        _busy = true;
        _install.IsEnabled = _open.IsEnabled = false;
        string? error = null;
        try { await Shaders.InstallAsync(s => Dispatcher.BeginInvoke(() => { if (_busy) _state.Description = s; })); }
        catch (Exception ex) { Logger.Write(ex, "Shader install failed"); error = ex.Message; }
        _busy = false;
        if (error is null && first) _on.IsChecked = Settings.ShadersEnabled = true; // that is what the button was pressed for
        OnShown();
        if (error is not null) Ui.Warn($"The shaders could not be installed:\n\n{error}");
    }

    private void AddPreset()
    {
        var dlg = new OpenFileDialog { Title = "Add a ReShade preset", Filter = "ReShade presets (*.ini)|*.ini" };
        if (dlg.ShowDialog() != true) return;
        Ui.Try(() => { Shaders.Preset = Shaders.AddPreset(dlg.FileName); OnShown(); });
    }
}
