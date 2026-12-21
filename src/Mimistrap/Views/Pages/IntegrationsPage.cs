using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

/// <summary>Everything that runs next to Roblox. Same place and order as in Bloxstrap 2.9.1.</summary>
public class IntegrationsPage : SettingsPage
{
    public override string Title => "Integrations";
    public override string Group => "Main";
    public override string Glyph => "\uE710";

    private readonly StackPanel _programs = new();

    public IntegrationsPage(Settings settings) : base(settings, "Extra features that run alongside Roblox.")
    {
        Section("Activity tracking");
        Toggle("Remember games", "Keeps the games of the last five days on this PC. Never the server or your account.",
            () => Settings.KeepHistory, v => Settings.KeepHistory = v, "history rejoin activity");
        Link("Recent games", "Play one again or copy its link.", "Recent games", "history rejoin");
        Toggle("Don't go back to the Roblox app", "Closes Roblox when you leave a game. Teleports between places don't count as leaving.",
            () => Settings.ExitOnLeave, v => Settings.ExitOnLeave = v, "exit desktop app home close leave");

        Section("Discord Rich Presence");
        Link("Discord", "What friends see on your profile while you play or change settings here.", "Discord", "rpc rich presence status activity");

        Section("Roblox window");
        Toggle("Game name in the title", "\"Roblox - Game name\" while you are in a game.",
            () => Settings.GameNameInTitle, v => Settings.GameNameInTitle = v, "taskbar");
        Toggle("Game icon", "On the window and the taskbar while you are in a game.",
            () => Settings.GameIconOnWindow, v => Settings.GameIconOnWindow = v, "taskbar");
        Toggle("Borderless fullscreen", "Fills the screen, and switching to other windows is instant.",
            () => Settings.Borderless, v => Settings.Borderless = v, "windowed alt tab").Help("This is not Roblox's own fullscreen. Don't press F11 while it is on.");

        Section("Miscellaneous");
        Toggle("Allow multi-instance launching", "Have more than one Roblox window open at the same time.",
            () => Settings.MultiInstance, v => Settings.MultiInstance = v, "several multiple accounts alt second")
            .Help("Start every window from Blimpstrap or the website. Roblox forbids several clients at once, so your account can be punished for it.");

        Section("Custom integrations", "Other programs that open together with Roblox.");
        Row("Add a program", "It opens after Roblox starts, unless it is already open.", Ui.Button("Add program", AddProgram), "custom app autostart companion");
        Add(_programs);
        ShowPrograms();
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
            var name = Path.GetFileNameWithoutExtension(c.Path);
            var label = Ui.Muted("Start options");
            label.VerticalAlignment = VerticalAlignment.Center;
            var args = new TextBox { Width = 120, Text = c.Arguments, ToolTip = "Start options (can stay empty)" };
            System.Windows.Automation.AutomationProperties.SetName(args, $"{name}: start options");
            args.TextChanged += (_, _) => c.Arguments = args.Text;
            var close = new CheckBox { Content = "Close with Roblox", IsChecked = c.CloseAfter, VerticalAlignment = VerticalAlignment.Center };
            close.Click += (_, _) => c.CloseAfter = close.IsChecked == true;
            _programs.Children.Add(new SettingRow(this, "Custom integrations", name, File.Exists(c.Path) ? c.Path : $"Not found: {c.Path}",
                Ui.Across(label, args, close, Ui.Button("Remove", () => { Settings.Programs.Remove(c); ShowPrograms(); })), ""));
        }
    }
}
