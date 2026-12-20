using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Windows;
using Mimistrap.Core;

namespace Mimistrap.Views;

public partial class MainWindow : Window
{
    private readonly Settings _settings = Settings.Load();

    public MainWindow()
    {
        InitializeComponent();
        Closed += (_, _) => Application.Current.Shutdown();
        LoadIntoUi();
    }

    private void LoadIntoUi()
    {
        var state = State.Load();
        VersionText.Text = state.InstalledVersion is { } v ? $"Roblox {v} ({state.InstalledVersionGuid})" : "Roblox: not installed yet";
        ProtocolText.Text = ProtocolHandler.IsRegistered()
            ? "Mimistrap opens Roblox links from the website."
            : "Another launcher currently opens Roblox links from the website.";

        ChannelBox.Text = _settings.Channel;
        ModsCheck.IsChecked = _settings.ApplyModifications;
        RpcCheck.IsChecked = _settings.DiscordRpcEnabled;
        BrandingCheck.IsChecked = _settings.ShowMimistrapBranding;
        CreatorCheck.IsChecked = _settings.ShowGameCreator;
        GamePageCheck.IsChecked = _settings.ShowGamePageButton;
        JoinCheck.IsChecked = _settings.ShowJoinButton;
        AppIdBox.Text = _settings.DiscordAppId;
        FlagsBox.Text = _settings.FastFlags.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
    }

    private bool SaveFromUi()
    {
        JsonObject flags;
        try
        {
            flags = JsonNode.Parse(string.IsNullOrWhiteSpace(FlagsBox.Text) ? "{}" : FlagsBox.Text) as JsonObject
                    ?? throw new FormatException("FastFlags must be a JSON object, like { \"FlagName\": \"value\" }");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"FastFlags JSON is invalid:\n\n{ex.Message}", "Mimistrap", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        _settings.Channel = string.IsNullOrWhiteSpace(ChannelBox.Text) ? "LIVE" : ChannelBox.Text.Trim();
        _settings.ApplyModifications = ModsCheck.IsChecked == true;
        _settings.DiscordRpcEnabled = RpcCheck.IsChecked == true;
        _settings.ShowMimistrapBranding = BrandingCheck.IsChecked == true;
        _settings.ShowGameCreator = CreatorCheck.IsChecked == true;
        _settings.ShowGamePageButton = GamePageCheck.IsChecked == true;
        _settings.ShowJoinButton = JoinCheck.IsChecked == true;
        _settings.DiscordAppId = AppIdBox.Text.Trim();
        _settings.FastFlags = flags;
        _settings.Save();
        SavedText.Text = $"Saved {DateTime.Now:HH:mm:ss}";
        return true;
    }

    private void Save_Click(object sender, RoutedEventArgs e) => SaveFromUi();

    private void Launch_Click(object sender, RoutedEventArgs e)
    {
        if (!SaveFromUi()) return;
        Process.Start(new ProcessStartInfo(Paths.Executable, "-player") { UseShellExecute = false });
    }

    private void Register_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(
            "Make Mimistrap open Roblox when you click Play on the website?\n\nThis replaces the current launcher (e.g. Voidstrap) for roblox:// links. You can switch back from that launcher's settings.",
            "Mimistrap", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;
        ProtocolHandler.Register();
        LoadIntoUi();
    }

    private void OpenMods_Click(object sender, RoutedEventArgs e)
    {
        Paths.EnsureCreated();
        Process.Start("explorer.exe", Paths.Modifications);
    }

    private void OpenLogs_Click(object sender, RoutedEventArgs e)
    {
        Paths.EnsureCreated();
        Process.Start("explorer.exe", Paths.Logs);
    }
}
