using System.Windows;
using System.Windows.Controls;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class FleasionPage : SettingsPage
{
    public override string Title => "Fleasion";
    public override string Group => "Roblox";
    public override string Glyph => "\uE8AB";

    private const int Ours = 0, Official = 1, OwnFile = 2;

    private readonly SettingRow _status, _paused, _installed, _use, _closing;
    private readonly Button _install, _open, _remove;
    private readonly ComboBox _version;
    private FleasionStatus? _now;
    private bool _busy, _filling;

    public FleasionPage(Settings settings) : base(settings, "Needed for old menus and for Fast Flags that Roblox normally blocks. It can get your account banned.")
    {
        Section("Status");
        _status = Row("Does it work today?", "Checking...", Ui.Button("Check again", () => _ = CheckAsync()), "broken patched error 529");
        _paused = Row("Paused to protect your account", "", Ui.Button("Use it anyway", Resume), "kick 268 ban stopped");
        _use = Choice("Use Fleasion", "\"When it works\" checks this at each launch. If it is broken, or Roblox has kicked you, Roblox starts normally without it.",
            new[] { ("Auto", "When it works"), ("Always", "Always, even if broken"), ("Off", "Never") },
            () => Fleasion.IsOn(Settings) ? Settings.FleasionMode : "Off", Use, "autostart on off enable");

        Section("Version");
        _version = new ComboBox { MinWidth = 190, ItemsSource = new[] { "Blimpstrap's version", "Official app", "My own file" } };
        _version.SelectionChanged += (_, _) => { if (!_filling) ChangeVersion(); };
        Row("Version", "", _version, "official blimpstrap mimi hidden tray own beta test build source")
            .Help("Blimpstrap's version: nothing to set up. It has no window and no icon next to the clock, gets its flags from the pages here, and starts and closes together with Roblox. Official app: the same program with its own window, where you can also swap skins and sounds. My own file: a Fleasion.exe you pick yourself. It is not updated.");
        _install = Ui.Button("Install", () => _ = InstallAsync());
        _open = Ui.Button("Open", () => Ui.Try(Fleasion.Open));
        _remove = Ui.Button("Uninstall", Remove);
        _installed = Row("Fleasion", "", Ui.Across(_install, _open, _remove), "download update version replacer dashboard remove delete uninstall own exe");
        _closing = Row("Closing it", "", null, "tray background exit");

        Section("About");
        Row("Made by the Fleasion team", "A separate open source program (GPL-3.0), downloaded from its official GitHub page. Blimpstrap's version is the same file, only started without its window.",
            Ui.Button("GitHub", () => Ui.Open("https://github.com/" + Fleasion.Repo)), "credits licence");
        Refresh();
    }

    public override void OnShown()
    {
        Refresh();
        if (_now is null && !Screenshots.Active) _ = CheckAsync();
    }

    private void Use(string mode)
    {
        if (_filling) return;
        if (mode != "Off" && !FleasionWarning.TurnOn(Settings, Window.GetWindow(this))) mode = "Off";
        Settings.FleasionMode = mode;
        Dispatcher.BeginInvoke(Refresh);
    }

    private void Resume()
    {
        if (!Ui.Confirm("Use Fleasion again? If Roblox kicked you because of it, it can happen again, and it can end in a ban.")) return;
        Ui.Try(() => { var state = State.Load(); state.FleasionPause = null; state.Save(); });
        Refresh();
    }

    private void Refresh()
    {
        _filling = true;
        ((ComboBox)_use.Control!).SelectedIndex = !Fleasion.IsOn(Settings) ? 2 : Settings.FleasionMode == "Always" ? 1 : 0; // the Mods page can change it too
        bool installed = Fleasion.IsInstalled, own = Fleasion.IsOwnFile;
        if (_version.SelectedIndex < 0) _version.SelectedIndex = own ? OwnFile : Settings.FleasionVersion == "Official" ? Official : Ours;
        _filling = false;

        var version = Fleasion.InstalledVersion;
        var state = State.Load();
        _paused.Shown = Settings.FleasionMode != "Always" && state.FleasionPause?.Covers(state.InstalledVersionGuid ?? "", version) == true;
        _paused.Description = $"{state.FleasionPause?.Why} Roblox starts without it until Roblox or Fleasion gets an update.";
        _closing.Description = _version.SelectedIndex == Ours ? "Blimpstrap closes it together with Roblox." : "Fleasion stays next to the clock after Roblox closes. Right-click its icon there to quit.";

        bool newer = _now?.Latest is { } l && l.Version != version;
        _version.IsEnabled = !_busy;
        _remove.Visibility = installed ? Visibility.Visible : Visibility.Collapsed;
        _open.Visibility = installed && _version.SelectedIndex != Ours ? Visibility.Visible : Visibility.Collapsed;
        _remove.IsEnabled = _open.IsEnabled = !_busy;
        if (_version.SelectedIndex == OwnFile)
        {
            _installed.Description = own ? "Your own file is used." : (installed ? $"The official {version} is installed. " : "") + "Pick your Fleasion.exe.";
            _install.Content = own ? "Change file" : "Choose file";
            _install.IsEnabled = !_busy;
            return;
        }
        if (own)
        {
            _installed.Description = "Your own file is installed. Press Change to go back to the official one.";
            _install.Content = "Change";
            _install.IsEnabled = !_busy && newer;
            return;
        }
        _installed.Description = installed ? newer ? $"Installed: {version}. {_now!.Latest!.Version} is installed when Roblox starts." : $"Installed: {version}."
            : _now is { Latest: null } ? "Not installed. GitHub is busy, so the download can't be found right now. Try again later."
            : Fleasion.IsOn(Settings) ? "Not installed yet. It is downloaded when Roblox starts." : "Not installed.";
        _install.Content = installed ? "Update" : "Install";
        _install.IsEnabled = !_busy && newer;
    }

    private void ChangeVersion()
    {
        if (_version.SelectedIndex != OwnFile) Settings.FleasionVersion = _version.SelectedIndex == Official ? "Official" : "Blimpstrap";
        Refresh();
    }

    private void Remove()
    {
        if (!Ui.Confirm("Uninstall Fleasion? Old menus and other things that need it stop working. Its own settings stay.")) return;
        Ui.Try(() => { Fleasion.Uninstall(); Settings.FleasionMode = "Off"; }); // or the next launch would install it again
        _version.SelectedIndex = Settings.FleasionVersion == "Official" ? Official : Ours;
        Refresh();
    }

    private void UseOwn()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Choose Fleasion", Filter = "Fleasion (*.exe)|*.exe" };
        if (dlg.ShowDialog() == true) Ui.Try(() => Fleasion.UseOwn(dlg.FileName));
        Refresh();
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
        if (!FleasionWarning.TurnOn(Settings, Window.GetWindow(this))) return; // whoever installs it wants it to run
        if (_version.SelectedIndex == OwnFile) { UseOwn(); return; }
        if (_now?.Latest is not { } latest) return;
        _busy = true;
        Refresh();
        string? error = null;
        try { await Fleasion.InstallAsync(latest, s => Dispatcher.BeginInvoke(() => { if (_busy) _installed.Description = s; })); }
        catch (Exception ex) { Logger.Write(ex, "Fleasion install failed"); error = ex.Message; }
        _busy = false;
        Refresh();
        if (error is not null) Ui.Warn($"Fleasion could not be installed:\n\n{error}");
    }
}
