using System.Windows.Controls;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class FleasionPage : SettingsPage
{
    public override string Title => "Fleasion";
    public override string Group => "Roblox";
    public override string Glyph => "\uE8AB";

    private readonly SettingRow _status, _installed, _use;
    private readonly Button _install, _open, _remove;
    private readonly ComboBox _version;
    private FleasionStatus? _now;
    private bool _busy;

    public FleasionPage(Settings settings) : base(settings, "Swaps textures, sounds, meshes and skins while you play, and passes on FastFlags that Roblox normally blocks.")
    {
        Section("Status");
        _status = Row("Does it work today?", "Checking...", Ui.Button("Check again", () => _ = CheckAsync()), "broken patched error 529");
        _install = Ui.Button("Install", () => _ = InstallAsync());
        _open = Ui.Button("Open", () => Ui.Try(Fleasion.Open));
        _remove = Ui.Button("Uninstall", Remove);
        _version = new ComboBox { MinWidth = 190, ItemsSource = new[] { "Official", "Mimi's version" }, SelectedIndex = Fleasion.IsOwnFile ? 1 : 0 };
        _version.SelectionChanged += (_, _) => Refresh();
        Row("Version", "", _version, "official mimi own beta test build source")
            .Help("Official: the newest finished version from its makers, updated by itself. Mimi's version: a Fleasion.exe you pick yourself, for example a test version. It always starts with Roblox and is not updated.");
        _installed = Row("Fleasion", "", Ui.Across(_install, _open, _remove), "download update version replacer dashboard remove delete uninstall own exe");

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
        bool newer = _now?.Latest is { } l && l.Version != version, installed = Fleasion.IsInstalled, own = Fleasion.IsOwnFile;
        _version.IsEnabled = !_busy;
        _remove.Visibility = installed ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        _remove.IsEnabled = _open.IsEnabled = installed && !_busy;
        if (Mimis)
        {
            _installed.Description = own ? "Mimi's version is installed." : (installed ? $"The official {version} is installed. " : "") + "Mimi's version is not online yet, so pick the file yourself.";
            _install.Content = own ? "Change file" : "Choose file";
            _install.IsEnabled = !_busy;
            return;
        }
        if (own)
        {
            _installed.Description = "Mimi's version is installed. Press Change to go back to the official one.";
            _install.Content = "Change";
            _install.IsEnabled = !_busy && newer;
            return;
        }
        _installed.Description = !Fleasion.IsInstalled ? _now is { Latest: null } ? "Not installed. GitHub is busy, so the download can't be found right now. Try again later." : "Not installed." : newer ? $"Installed: {version}. {_now!.Latest!.Version} is available." : $"Installed: {version}.";
        _install.Content = Fleasion.IsInstalled ? "Update" : "Install";
        _install.IsEnabled = !_busy && newer;
    }

    private bool Mimis => _version.SelectedIndex == 1;

    private void Remove()
    {
        if (!Ui.Confirm("Uninstall Fleasion? Old menus and other things that need it stop working. Its own settings stay.")) return;
        Ui.Try(() => { Fleasion.Uninstall(); Settings.FleasionMode = "Off"; }); // or the next launch would install it again
        Refresh();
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
        if (Mimis && Fleasion.MimiRepo.Length == 0) { UseOwn(); return; }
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
