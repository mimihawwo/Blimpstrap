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
        Section("Look");
        Choice("Theme", "Only changes this settings window. Launch window styles keep their own colours.",
            new[] { ("System", "Same as Windows"), ("Light", "Light"), ("Dark", "Dark") },
            () => Settings.Theme, v => { Settings.Theme = v; Ui.ApplyTheme(v); }, "dark mode appearance");

        Section("Cleaner", "Never touches your mods, settings or the installed Roblox.");
        Choice("Delete old files", "Runs after Roblox starts.",
            new[] { ("0", "Never"), ("1", "After 1 day"), ("7", "After 1 week"), ("14", "After 2 weeks"), ("30", "After 1 month") },
            () => Settings.CleanerDays.ToString(), v => Settings.CleanerDays = int.Parse(v), "cache cleanup");
        Toggle("Download cache", "", () => Settings.CleanDownloads, v => Settings.CleanDownloads = v, "cleaner");
        Toggle("Blimpstrap logs", "", () => Settings.CleanMimistrapLogs, v => Settings.CleanMimistrapLogs = v, "cleaner");
        Toggle("Roblox logs", "", () => Settings.CleanRobloxLogs, v => Settings.CleanRobloxLogs = v, "cleaner");
        Row("Clean now", "Shows what would be deleted first.", Ui.Button("Clean now", CleanNow), "cleaner");

        Section("Files");
        Row("Backup", "Saves every setting and FastFlag to one file. Mod files are not in it. Loading one keeps your install folder and the programs that start with Roblox.",
            Ui.Across(Ui.Button("Save backup", SaveBackup), Ui.Button("Load backup", LoadBackup)), "export import settings transfer");
        Row("Setup", "Go through the welcome steps again.", Ui.Button("Open setup", OpenSetup), "welcome first run tour");
        Row("Logs", "Useful when something goes wrong.", Ui.Button("Open folder", () => { Paths.EnsureCreated(); Ui.Open(Paths.Logs); }), "log support");
        Row("Blimpstrap data", "Settings, mods and icons.", Ui.Button("Open folder", () => { Paths.EnsureCreated(); Ui.Open(Paths.Base); }), "folder");
        Row("Reset all settings", "Your mods, history and installed Roblox stay.", Ui.Button("Reset", Reset), "default");

        Section("About");
        Row("Terms of use", "What you agreed to when you started this launcher.", Ui.Button("Read", () => TermsWindow.Read(Window.GetWindow(this)!)), "ban risk responsibility rules");
        Row($"Blimpstrap {typeof(App).Assembly.GetName().Version!.ToString(3)}", "Not affiliated with Roblox Corporation. Old Roblox icons are packaged by the Bloxstrap project (MIT licence) and belong to Roblox. Discord status uses DiscordRichPresence (MIT licence).",
            null, "version credits licence license");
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
        System.Diagnostics.Process.Start(Paths.Executable, "--page Settings");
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
