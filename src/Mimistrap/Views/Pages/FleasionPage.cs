using System.Windows.Controls;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class FleasionPage : SettingsPage
{
    public override string Title => "Fleasion";
    public override string Group => "Roblox";
    public override string Glyph => "\uE8AB";

    private readonly SettingRow _status, _installed, _use;
    private readonly Button _install, _open;
    private FleasionStatus? _now;
    private bool _busy;

    public FleasionPage(Settings settings) : base(settings, "Swaps textures, sounds, meshes and skins while you play, and passes on FastFlags that Roblox normally blocks.")
    {
        Section("Status");
        _status = Row("Does it work today?", "Checking...", Ui.Button("Check again", () => _ = CheckAsync()), "broken patched error 529");
        _install = Ui.Button("Install", () => _ = InstallAsync());
        _open = Ui.Button("Open", () => Ui.Try(Fleasion.Open));
        _installed = Row("Fleasion", "", Ui.Across(_install, _open), "download update version replacer dashboard");
        Row("Use a file you have", "For a test version from Fleasion's makers.", Ui.Button("Choose file", UseOwn), "beta own exe test build")
            .Help("Blimpstrap copies the file, always starts it with Roblox and doesn't update it. \"Go back\" above switches to the normal version again.");

        Section("Starting with Roblox");
        _use = Choice("Use Fleasion", "\"When it works\" checks its official page at each launch. It installs, updates and starts Fleasion by itself, and leaves it out while it is broken.",
            new[] { ("Auto", "When it works"), ("Always", "Always, even if broken"), ("Off", "Never") },
            () => Settings.FleasionMode, v => Settings.FleasionMode = v, "autostart");
        Row("Closing it", "Fleasion stays next to the clock after Roblox closes. Right-click its icon there to quit.", null, "tray background exit");

        Section("About");
        Row("Made by the Fleasion team", "A separate open source program (GPL-3.0), downloaded from its official GitHub page.",
            Ui.Button("GitHub", () => Ui.Open("https://github.com/" + Fleasion.Repo)), "credits licence");
    }

    public override void OnShown()
    {
        Refresh();
        if (_now is null && !Screenshots.Active) _ = CheckAsync();
    }

    private void Refresh()
    {
        ((ComboBox)_use.Control!).SelectedIndex = Settings.FleasionMode switch { "Auto" => 0, "Always" => 1, _ => 2 }; // the Mods page can change it too
        var version = Fleasion.InstalledVersion;
        var newer = _now?.Latest is { } l && l.Version != version;
        if (Fleasion.IsOwnFile)
        {
            _installed.Description = "You are using your own file.";
            _install.Content = "Go back";
            _install.IsEnabled = !_busy && newer;
            _open.IsEnabled = !_busy;
            return;
        }
        _installed.Description = !Fleasion.IsInstalled ? _now is { Latest: null } ? "Not installed. GitHub is busy, so the download can't be found right now. Try again later." : "Not installed." : newer ? $"Installed: {version}. {_now!.Latest!.Version} is available." : $"Installed: {version}.";
        _install.Content = Fleasion.IsInstalled ? "Update" : "Install";
        _install.IsEnabled = !_busy && newer;
        _open.IsEnabled = !_busy && Fleasion.IsInstalled;
    }

    /// <summary>Whoever installs it wants it to run.</summary>
    private void TurnOn() { if (Settings.FleasionMode == "Off") Settings.FleasionMode = "Auto"; }

    private void UseOwn()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Choose Fleasion", Filter = "Fleasion (*.exe)|*.exe" };
        if (dlg.ShowDialog() == true) Ui.Try(() => { Fleasion.UseOwn(dlg.FileName); TurnOn(); Refresh(); });
    }

    private async Task CheckAsync()
    {
        _status.Description = "Checking...";
        try
        {
            _now = await Fleasion.CheckAsync();
            _status.Description = _now.Works == true
                ? "Its makers report no problems."
                : $"Not right now. Its makers write: \"{_now.Notice}\"";
        }
        catch (Exception ex) { Logger.Write(ex, "Fleasion check failed"); _status.Description = $"Could not check: {ex.Message}"; }
        if (!_busy) Refresh();
    }

    private async Task InstallAsync()
    {
        if (_now?.Latest is not { } latest) return;
        _busy = true;
        Refresh();
        string? error = null;
        try { await Fleasion.InstallAsync(latest, s => Dispatcher.BeginInvoke(() => { if (_busy) _installed.Description = s; })); }
        catch (Exception ex) { Logger.Write(ex, "Fleasion install failed"); error = ex.Message; }
        _busy = false;
        if (error is null) TurnOn();
        Refresh();
        if (error is not null) Ui.Warn($"Fleasion could not be installed:\n\n{error}");
    }
}
