using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Mimistrap.Core;
using Mimistrap.Loaders;

namespace Mimistrap.Views.Pages;

public class LaunchPage : SettingsPage
{
    public override string Title => "Launch";
    public override string Group => "Play";
    public override string Glyph => "\uE768";

    private readonly SettingRow _version, _links;
    private readonly Button _check;
    private readonly StackPanel _programs = new();

    public LaunchPage(Settings settings) : base(settings, "Install, update and start Roblox.")
    {
        Section("Roblox");
        _version = Row("Roblox Player", "", Ui.Across(_check = Ui.Button("Check for updates", CheckUpdate), Ui.Button("Repair", Repair)), "install update repair version");
        _links = Row("Website links", "", Ui.Button("Make default", Register), "default launcher protocol play button browser");

        Section("Starting Roblox");
        Toggle("Allow several Roblox windows", "Play on more than one account or in more than one game at once. Start every window from here or the website.",
            () => Settings.MultiInstance, v => Settings.MultiInstance = v, "multi instance multiple accounts alt second");
        Toggle("Ask before a second launch", "Only when several windows are not allowed. Then a new launch ends the game you are in.",
            () => Settings.ConfirmSecondLaunch, v => Settings.ConfirmSecondLaunch = v, "confirm");
        Toggle("Close Roblox when I leave a game", "Goes back to the desktop instead of the Roblox home screen. Teleports between places don't count as leaving.",
            () => Settings.ExitOnLeave, v => Settings.ExitOnLeave = v, "exit desktop app home");

        Choice("Roblox priority", "Higher can help when other programs slow the game down. Roblox may refuse the change.",
            new[] { ("Normal", "Normal"), ("AboveNormal", "Above normal"), ("High", "High") }, () => Settings.Priority, v => Settings.Priority = v, "cpu performance process");

        Section("Programs that start with Roblox", "For example a music player, a recorder or a macro tool.");
        Row("Add a program", "It opens after Roblox starts, unless it is already open.", Ui.Button("Add program", AddProgram), "integrations custom app autostart companion");
        Add(_programs);
        ShowPrograms();

        Section("Shortcuts", "Nothing is added until you press a button. Each shortcut keeps its own name and icon.");
        ShortcutRow("Launch Roblox", "Opens the Roblox app without the website.", "Roblox", () => "-player", null);
        var game = new TextBox { Width = 230 };
        ShortcutRow("Launch a game", "Paste a roblox.com game link or a place ID. Private server codes are not saved.", "My game",
            () => Core.Shortcuts.ParsePlaceId(game.Text) is { } id ? $"\"{Core.Shortcuts.GameUri(id)}\"" : throw new ArgumentException("That is not a Roblox game link or place ID."), game);
        ShortcutRow("Blimpstrap settings", "Opens this window.", "Blimpstrap", () => "", null, "mimistrap");

        Section("Install location");
        var path = new TextBox { Width = 330, IsReadOnly = true, Text = Paths.Versions };
        void SetRoot(string? root)
        {
            Settings.RobloxRoot = root;
            path.Text = VersionsIn(root);
        }
        Row("Folder", "Where Roblox is installed. Files that are already installed stay where they are, and Roblox downloads again into the new folder.",
            Ui.Across(path, Ui.Button("Browse", () => Browse(SetRoot)), Ui.Button("Reset", () => SetRoot(null))), "path drive games directory");
    }

    public override void OnShown()
    {
        var state = State.Load();
        _version.Description = state.InstalledVersion is { } v && state.InstalledVersionGuid is { } id && RobloxDeployment.IsInstalled(id) ? $"Installed: {v}" : "Not installed yet. It installs on the first launch.";
        var ours = ProtocolHandler.IsRegistered();
        _links.Description = ours ? "Blimpstrap opens Roblox when you press Play on the website." : "Another launcher opens Roblox when you press Play on the website.";
        _links.Control!.IsEnabled = !ours;
    }

    private void AddProgram()
    {
        var dlg = new OpenFileDialog { Title = "Choose a program", Filter = "Programs (*.exe)|*.exe" };
        if (dlg.ShowDialog() != true) return;
        if (Settings.Programs.Any(p => p.Path.Equals(dlg.FileName, StringComparison.OrdinalIgnoreCase))) { Ui.Warn("That program is already in the list."); return; }
        Settings.Programs.Add(new Companion { Path = dlg.FileName });
        ShowPrograms();
    }

    private void ShowPrograms()
    {
        _programs.Children.Clear();
        foreach (var c in Settings.Programs)
        {
            var name = System.IO.Path.GetFileNameWithoutExtension(c.Path);
            var label = Ui.Muted("Start options");
            label.VerticalAlignment = VerticalAlignment.Center;
            var args = new TextBox { Width = 120, Text = c.Arguments, ToolTip = "Start options (can stay empty)" };
            System.Windows.Automation.AutomationProperties.SetName(args, $"{name}: start options");
            args.TextChanged += (_, _) => c.Arguments = args.Text;
            var close = new CheckBox { Content = "Close with Roblox", IsChecked = c.CloseAfter, VerticalAlignment = VerticalAlignment.Center };
            close.Click += (_, _) => c.CloseAfter = close.IsChecked == true;
            _programs.Children.Add(new SettingRow(this, "Programs that start with Roblox", name, File.Exists(c.Path) ? c.Path : $"Not found: {c.Path}",
                Ui.Across(label, args, close, Ui.Button("Remove", () => { Settings.Programs.Remove(c); ShowPrograms(); })), ""));
        }
    }

    private async void CheckUpdate()
    {
        _check.IsEnabled = false;
        try
        {
            var latest = await RobloxDeployment.GetLatestVersionAsync(Settings.Channel);
            _version.Description = RobloxDeployment.IsInstalled(latest.VersionGuid)
                ? $"Installed: {latest.Version}. This is the latest version."
                : $"Version {latest.Version} is available. It installs on the next launch.";
        }
        catch (Exception ex)
        {
            Logger.Write(ex, "Update check failed");
            _version.Description = $"Could not check for updates: {ex.Message}";
        }
        finally { _check.IsEnabled = true; }
    }

    private void Repair()
    {
        if (LaunchController.RunningClients() > 0) { Ui.Warn("Close Roblox first."); return; }
        if (!Ui.Confirm("Install Roblox again on the next launch? Files that are still in the download cache are not downloaded twice.")) return;
        var state = State.Load();
        state.Reinstall = true;
        state.Save();
        _version.Description = "Roblox installs again on the next launch.";
    }

    private void Register()
    {
        if (!Ui.Confirm("Make Blimpstrap open Roblox when you press Play on the website?\n\nThis replaces your current launcher for those links. You can switch back in that launcher's own settings.")) return;
        ProtocolHandler.Register();
        OnShown();
    }

    public static string VersionsIn(string? root) => root is null ? Path.Combine(Paths.Base, "Versions") : Path.Combine(root, "Mimistrap", "Versions");

    public static void Browse(Action<string?> set)
    {
        var dlg = new OpenFolderDialog { Title = "Choose where to install Roblox" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var probe = Path.Combine(dlg.FolderName, $".mimistrap-{Guid.NewGuid():N}");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            var free = new DriveInfo(Path.GetPathRoot(dlg.FolderName)!).AvailableFreeSpace;
            if (free < 2L << 30) { Ui.Warn("That drive has less than 2 GB free. Pick another one."); return; }
            set(dlg.FolderName);
        }
        catch (Exception ex) { Ui.Warn($"Blimpstrap can't write to that folder:\n\n{ex.Message}"); }
    }

    private void ShortcutRow(string title, string description, string name, Func<string> args, TextBox? extra, string icon = "late-2015")
    {
        var nameBox = new TextBox { Width = 130, Text = name };
        System.Windows.Automation.AutomationProperties.SetName(nameBox, $"{title}: shortcut name");
        var icons = IconPicker.Create(icon, null, out var selected);
        var place = new ComboBox { ItemsSource = new[] { "Desktop", "Start menu" }, SelectedIndex = 0, MinWidth = 112 };
        System.Windows.Automation.AutomationProperties.SetName(place, $"{title}: where");
        var create = Ui.Button("Create", () =>
        {
            try
            {
                var (id, custom) = selected();
                var file = Core.Shortcuts.Create(place.SelectedIndex == 0 ? Core.Shortcuts.Desktop : Core.Shortcuts.StartMenu,
                    nameBox.Text, args(), IconLibrary.IcoFile(id, custom));
                MessageBox.Show($"Created \"{Path.GetFileNameWithoutExtension(file)}\".", "Blimpstrap");
            }
            catch (Exception ex) { Ui.Warn(ex.Message); }
        });
        var controls = Ui.Across(nameBox, icons, place, create);
        if (extra is null) { Row(title, description, controls, "shortcut icon desktop start menu"); return; }
        System.Windows.Automation.AutomationProperties.SetName(extra, $"{title}: link or place ID");
        extra.HorizontalAlignment = HorizontalAlignment.Stretch;
        extra.Width = double.NaN;
        extra.Margin = new Thickness(0, 0, 0, 8);
        Row(title, description, new StackPanel { Children = { extra, controls } }, "shortcut icon desktop start menu place game experience");
    }
}

/// <summary>Icon drop-down with thumbnails.</summary>
public static class IconPicker
{
    private record Item(string Id, string Name, System.Windows.Media.ImageSource? Image) { public override string ToString() => Name; }

    /// <summary>A template, because controls used directly as items stretch the whole row once one is picked.</summary>
    private static readonly DataTemplate Template = (DataTemplate)System.Windows.Markup.XamlReader.Parse("""
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
          <StackPanel Orientation="Horizontal">
            <Image Source="{Binding Image}" Width="18" Height="18" Margin="0,0,8,0" />
            <TextBlock Text="{Binding Name}" VerticalAlignment="Center" />
          </StackPanel>
        </DataTemplate>
        """);

    public static ComboBox Create(string id, string? customPath, out Func<(string Id, string? Path)> selected, Action<string, string?>? changed = null)
    {
        string? custom = customPath;
        var combo = new ComboBox { MinWidth = 150, ItemTemplate = Template };
        System.Windows.Automation.AutomationProperties.SetName(combo, "Icon");
        foreach (var icon in IconLibrary.All)
        {
            combo.Items.Add(new Item(icon.Id, icon.Name, icon.Id == "custom" ? null : IconLibrary.Load(icon.Id)));
        }
        int Index(string i) => Math.Max(0, IconLibrary.All.ToList().FindIndex(x => x.Id == i));
        combo.SelectedIndex = Index(id);
        var last = combo.SelectedIndex;
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex < 0 || combo.SelectedIndex == last) return;
            var pick = ((Item)combo.SelectedItem).Id;
            if (pick == "custom")
            {
                var dlg = new OpenFileDialog { Title = "Choose an icon", Filter = "Icons (*.ico)|*.ico" };
                if (dlg.ShowDialog() != true) { combo.SelectedIndex = last; return; }
                custom = dlg.FileName;
            }
            last = combo.SelectedIndex;
            changed?.Invoke(pick, custom);
        };
        selected = () => (((Item)combo.SelectedItem).Id, custom);
        return combo;
    }
}
