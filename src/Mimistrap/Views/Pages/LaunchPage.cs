using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Mimistrap.Core;
using Mimistrap.Loaders;

namespace Mimistrap.Views.Pages;

public class LaunchPage : SettingsPage
{
    public override string Title => "Bootstrapper";
    public override string Group => "Main";
    public override string Glyph => "\uE768";

    private readonly SettingRow _version, _links, _notInstalled;
    private readonly Button _check;

    public LaunchPage(Settings settings) : base(settings, "How Blimpstrap installs, updates and starts Roblox.")
    {
        _notInstalled = Row("Blimpstrap isn't installed yet", "Install it to find it in the Start menu and in Windows' list of apps, where you can also uninstall it.",
            Ui.Button("Install Blimpstrap", () => GeneralPage.InstallHere(this), accent: true), "uninstall setup");
        Section("Roblox");
        _version = Row("Roblox Player", "", Ui.Across(_check = Ui.Button("Check for updates", CheckUpdate), Ui.Button("Repair", Repair)), "install update repair version");
        Link("Roblox versions", "Install an older Roblox, and choose which one starts.", "Roblox versions", "downgrade rdd build");
        _links = Row("Website links", "", Ui.Button("Make default", Register), "default launcher protocol play button browser");

        Section("Behaviour");
        Toggle("Ask before a second launch", "Only when multi-instance is off. Then a new launch ends the game you are in.",
            () => Settings.ConfirmSecondLaunch, v => Settings.ConfirmSecondLaunch = v, "confirm");
        Choice("Roblox priority", "Higher can help when other programs slow the game down. Roblox may refuse the change.",
            new[] { ("Normal", "Normal"), ("AboveNormal", "Above normal"), ("High", "High") }, () => Settings.Priority, v => Settings.Priority = v, "cpu performance process");

        Section("Install location");
        var path = new TextBox { Width = 330, IsReadOnly = true, Text = Paths.HomeIn(Settings.RobloxRoot) };
        void SetRoot(string? root)
        {
            Settings.RobloxRoot = root;
            path.Text = Paths.HomeIn(root);
        }
        Row("Folder", "Blimpstrap and Roblox are both in here. After a change, Blimpstrap moves when you save, and Roblox downloads again at the next launch.",
            Ui.Across(path, Ui.Button("Browse", () => Browse(SetRoot)), Ui.Button("Reset", () => SetRoot(null))), "path drive games directory");
    }

    public override void OnShown()
    {
        _notInstalled.Visibility = Installation.IsInstalled ? Visibility.Collapsed : Visibility.Visible;
        var state = State.Load();
        _version.Description = state.InstalledVersion is { } v && state.InstalledVersionGuid is { } id && RobloxDeployment.IsInstalled(id) ? $"Installed: {v} ({id})" : "Not installed yet. It installs on the first launch.";
        if (Settings.RobloxVersion is not null) _version.Description += "\nYou chose this one under Roblox versions, so Roblox isn't updated.";
        var ours = ProtocolHandler.IsRegistered();
        _links.Description = ours ? "Blimpstrap opens Roblox when you press Play on the website." : !Screenshots.Active && ProtocolHandler.Missing() is { } missing ? ProtocolHandler.Explain(missing) : "Another launcher opens Roblox when you press Play on the website.";
        _links.Control!.IsEnabled = !ours;
    }

    private async void CheckUpdate()
    {
        _check.IsEnabled = false;
        try
        {
            var latest = await RobloxDeployment.GetLatestVersionAsync(Settings.Channel);
            _version.Description = RobloxDeployment.IsInstalled(latest.VersionGuid)
                ? $"Installed: {latest.Version} ({latest.VersionGuid}). This is the latest version."
                : Settings.RobloxVersion is null ? $"Version {latest.Version} is available. It installs on the next launch." : $"Version {latest.Version} is available. To use it, choose \"Always the newest\" under Roblox versions.";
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

    public static void Browse(Action<string?> set)
    {
        var dlg = new OpenFolderDialog { Title = "Choose where to install Blimpstrap and Roblox" };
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
        combo.Tag = new Action<string, string?>((i, path) => { if (i == "custom") custom = path; last = Index(i); combo.SelectedIndex = last; });
        selected = () => (((Item)combo.SelectedItem).Id, custom);
        return combo;
    }

    /// <summary>Shows an icon that is already in use, without reporting it as a change.</summary>
    public static void Select(ComboBox picker, string id, string? path) =>
        ((Action<string, string?>)picker.Tag)(IconLibrary.All.Any(i => i.Id == id) ? id : "custom", path);
}
