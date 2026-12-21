using System.Windows;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class GeneralPage : SettingsPage
{
    public override string Title => "Settings";
    public override string Group => "App";
    public override string Glyph => "\uE713";

    public GeneralPage(Settings settings) : base(settings, "Blimpstrap never starts with Windows and never hides in the tray. While you play it stays open only for the features you turned on.")
    {
        Section("Cleaner", "Never touches your mods, settings or the installed Roblox.");
        Choice("Delete old files", "Runs after Roblox starts.",
            new[] { ("0", "Never"), ("1", "After 1 day"), ("7", "After 1 week"), ("14", "After 2 weeks"), ("30", "After 1 month") },
            () => Settings.CleanerDays.ToString(), v => Settings.CleanerDays = int.Parse(v), "cache cleanup");
        Toggle("Download cache", "", () => Settings.CleanDownloads, v => Settings.CleanDownloads = v, "cleaner");
        Toggle("Blimpstrap logs", "", () => Settings.CleanMimistrapLogs, v => Settings.CleanMimistrapLogs = v, "cleaner");
        Toggle("Roblox logs", "", () => Settings.CleanRobloxLogs, v => Settings.CleanRobloxLogs = v, "cleaner");
        Row("Clean now", "Shows what would be deleted first.", Ui.Button("Clean now", CleanNow), "cleaner");

        Section("This program");
        Choice("Updates", "Blimpstrap gets its updates from its GitHub page.", new[] { ("Auto", "Automatic"), ("Ask", "Ask me first"), ("Off", "Off") },
            () => Settings.Updates, v => Settings.Updates = v, "look for new version online download auto update")
            .Help("Automatic: a new version is installed when you start Roblox, before the game opens. Ask me first: a button shows up at the bottom of this window. Off: it only looks when you press Check now.");
        _update = new UpdateRow(Row("Version", "", Ui.Button("Check now", () => { }), "update new version online up to date"), this);
        _install = Row("Install Blimpstrap", "", Ui.Button("Install", () => InstallHere(this)), "setup windows apps list");
        Row("Uninstall Blimpstrap", "Removes it with its shortcuts and the Roblox it installed. You can also do this in Windows, under Installed apps.",
            Ui.Button("Uninstall", () => new UninstallWindow { Owner = Window.GetWindow(this), WindowStartupLocation = WindowStartupLocation.CenterOwner }.ShowDialog()), "remove delete");

        Section("Files");
        Row("Backup", "Saves every setting and FastFlag to one file. Mod files are not in it. Loading one keeps your install folder and the programs that start with Roblox.",
            Ui.Across(Ui.Button("Save backup", SaveBackup), Ui.Button("Load backup", LoadBackup)), "export import settings transfer");
        Row("Setup", "Go through the welcome steps again.", Ui.Button("Open setup", OpenSetup), "welcome first run tour");
        Row("Logs", "Useful when something goes wrong.", Ui.Button("Open folder", () => { Paths.EnsureCreated(); Ui.Open(Paths.Logs); }), "log support");
        Row("Blimpstrap data", "Settings, mods and icons.", Ui.Button("Open folder", () => { Paths.EnsureCreated(); Ui.Open(Paths.Base); }), "folder");
        Row("Reset all settings", "Your mods, history and installed Roblox stay.", Ui.Button("Reset", Reset), "default");
    }

    private readonly SettingRow _install;
    private readonly UpdateRow _update;

    public override void OnShown()
    {
        _update.Show();
        _install.Description = Installation.IsInstalled ? "Installed. It is in Windows' list of apps." : "Not installed yet. Adds it to Windows' list of apps and to the Start menu.";
        ((System.Windows.Controls.Button)_install.Control!).Content = Installation.IsInstalled ? "Repair" : "Install";
    }

    /// <summary>Copies the program to its own folder. Also used by the Launch page.</summary>
    public static void InstallHere(SettingsPage page)
    {
        try
        {
            var first = !Installation.IsInstalled;
            Installation.Install();
            if (first && !Shortcuts.Ours().Any(s => s.Arguments.Length == 0 && Paths.Same(s.Folder, Shortcuts.StartMenu)))
                Shortcuts.Create(Shortcuts.StartMenu, "Blimpstrap", "", Loaders.IconLibrary.IcoFile("mimistrap"));
            page.OnShown();
            MessageBox.Show("Blimpstrap is installed. You can find it in the Start menu, and uninstall it in Windows under Installed apps.", "Blimpstrap");
        }
        catch (Exception ex) { Logger.Write(ex, "Install failed"); Ui.Warn($"Blimpstrap could not be installed:\n\n{ex.Message}"); }
    }

    private void SaveBackup()
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { FileName = $"Blimpstrap backup {DateTime.Now:yyyy-MM-dd}.json", Filter = "Blimpstrap backup (*.json)|*.json" };
        if (dlg.ShowDialog() == true) Ui.Try(() => File.WriteAllText(dlg.FileName, Settings.ToJson()));
    }

    private void LoadBackup()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Blimpstrap backup (*.json)|*.json" };
        if (dlg.ShowDialog() != true) return;
        Ui.Try(() =>
        {
            var restored = Settings.Restore(File.ReadAllText(dlg.FileName));
            if (!Ui.Confirm("Replace all your settings and FastFlags with this backup? Blimpstrap restarts afterwards.")) return;
            restored.Save();
            System.Diagnostics.Process.Start(Paths.Executable, "--page Settings");
            Environment.Exit(0);
        });
    }

    private void OpenSetup()
    {
        var main = (MainWindow)Window.GetWindow(this);
        if (main.HasUnsavedChanges) { Ui.Warn("Save your changes first, then open setup."); return; }
        var setup = new SetupWindow(Settings) { Owner = main };
        setup.ShowDialog();
        if (!setup.Finished) return;
        System.Diagnostics.Process.Start(Paths.Executable, setup.Play ? "-player" : "--page Settings");
        Environment.Exit(0);
    }

    private void CleanNow()
    {
        if (Settings.CleanerDays <= 0) { Ui.Warn("Choose an age under \"Delete old files\" first."); return; }
        var files = Cleaner.Find(Settings);
        if (files.Count == 0) { MessageBox.Show("Nothing is old enough to delete.", "Blimpstrap"); return; }
        if (!Ui.Confirm($"Delete {files.Count} file(s), {files.Sum(f => f.Length) / 1048576.0:0.#} MB?\n\n" +
                        string.Join('\n', files.GroupBy(f => f.DirectoryName).Select(g => $"{g.Count()} in {g.Key}")))) return;
        var (n, bytes) = Cleaner.Run(Settings, files);
        MessageBox.Show($"Deleted {n} file(s), {bytes / 1048576.0:0.#} MB.", "Blimpstrap");
    }

    private void Reset()
    {
        if (!Ui.Confirm("Put every Blimpstrap setting back to default? Blimpstrap closes afterwards.")) return;
        // keep the install folder, otherwise Roblox would be downloaded again
        new Settings { RobloxRoot = Settings.RobloxRoot, SetupDone = true, TermsAccepted = true }.Save();
        Environment.Exit(0); // skips the "save changes?" question, which would undo the reset
    }
}

/// <summary>The version with a Check now button. On the Settings and the About page.</summary>
public class UpdateRow
{
    private readonly SettingRow _row;
    private readonly SettingsPage _page;
    private readonly System.Windows.Controls.Button _check;

    public UpdateRow(SettingRow row, SettingsPage page)
    {
        (_row, _page, _check) = (row, page, (System.Windows.Controls.Button)row.Control!);
        _check.Click += async (_, _) => await CheckAsync();
    }

    public void Show() { if (_check.IsEnabled) _row.Description = $"You have {Installation.Mine.ToString(3)}."; }

    private async Task CheckAsync()
    {
        _check.IsEnabled = false;
        _row.Description = "Checking...";
        try { _row.Description = await ((MainWindow)Window.GetWindow(_page)).LookForUpdateAsync(tell: true) ? "There is a newer version. Press Update at the bottom of this window." : $"{Installation.Mine.ToString(3)} is the newest version."; }
        catch (Exception ex) { _row.Description = $"Could not check: {ex.Message}"; }
        finally { _check.IsEnabled = true; }
    }
}
