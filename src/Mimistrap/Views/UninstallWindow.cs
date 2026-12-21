using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Mimistrap.Core;

namespace Mimistrap.Views;

/// <summary>Opened from Windows' list of apps or from the settings.</summary>
public class UninstallWindow : Window
{
    private readonly CheckBox _all = new() { Content = "Also delete my settings, FastFlags, mods and game history" };
    private readonly TextBlock _status = Ui.Muted("");
    private bool _busy;

    public UninstallWindow()
    {
        Title = "Uninstall Blimpstrap";
        Icon = Loaders.IconLibrary.Load("mimistrap");
        Width = 520;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SetResourceReference(BackgroundProperty, "SkyBrush");

        var text = Ui.Text("This removes Blimpstrap, its shortcuts, the Roblox it installed, and ReShade and Fleasion if you added them here. Website links go back to the launcher that had them before. Your Roblox account and other launchers are not touched.", 13);
        text.Margin = new Thickness(0, 8, 0, 14);
        var bar = Ui.Across(Ui.Button("Uninstall", () => _ = GoAsync(), accent: true), new Button { Content = "Cancel", MinWidth = 84, IsCancel = true });
        bar.HorizontalAlignment = HorizontalAlignment.Right;
        bar.Margin = new Thickness(0, 18, 0, 0);
        _status.Margin = new Thickness(0, 12, 0, 0);
        Content = new StackPanel { Margin = new Thickness(26, 20, 26, 20), Children = { Ui.Text("Uninstall Blimpstrap?", 22, FontWeights.Bold), text, _all, _status, bar } };
        Chrome.Attach(this);
        Closing += (_, e) => e.Cancel = _busy;
    }

    private async Task GoAsync()
    {
        if (LaunchController.RunningClients() > 0) { Ui.Warn("Close Roblox first."); return; }
        var all = Process.GetProcessesByName("Blimpstrap");
        var open = all.Any(p => p.Id != Environment.ProcessId);
        foreach (var p in all) p.Dispose();
        if (open) { Ui.Warn("Blimpstrap is still open in another window. Close it first."); return; }

        var everything = _all.IsChecked == true;
        _busy = true;
        IsEnabled = false;
        _status.Text = "Removing...";
        var installed = Installation.IsInstalled;
        List<string> left;
        try { left = await Task.Run(() => Installation.Uninstall(everything)); }
        catch (Exception ex) { Logger.Write(ex, "Uninstall failed"); left = [ex.Message]; }
        _busy = false;
        Hide();
        var note = left.Count == 0 ? "Blimpstrap is uninstalled." : "Blimpstrap is uninstalled, but these could not be removed:\n\n" + string.Join("\n", left);
        if (!Installation.RunsInstalled) note += "\n\nThe file you started it from is still there. You can delete it yourself:\n" + Path.GetDirectoryName(Environment.ProcessPath);
        MessageBox.Show(note, "Blimpstrap");
        // last, because it only waits a few seconds for this program to be gone
        if (installed || everything) Installation.RemoveProgramAfterExit(everything);
        Environment.Exit(0);
    }
}
