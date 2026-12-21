using System.Windows;
using System.Windows.Controls;
using Mimistrap.Core;
using Mimistrap.Views.Pages;

namespace Mimistrap.Views;

/// <summary>Shown when a newer Blimpstrap is opened than the one that is installed.</summary>
public class UpdateWindow : Window
{
    private readonly TextBlock _status = Ui.Muted("");
    private bool _busy;

    public bool Updated { get; private set; }
    /// <summary>Use this copy without updating the installed one.</summary>
    public bool GoOn { get; private set; }

    public UpdateWindow(Version installed)
    {
        Title = "Update Blimpstrap";
        Icon = Loaders.IconLibrary.Load("mimistrap");
        Width = 540;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SetResourceReference(BackgroundProperty, "SkyBrush");

        var text = Ui.Text($"Version {installed.ToString(3)} is installed. Your settings, mods, shortcuts and Roblox stay as they are.", 13);
        text.Margin = new Thickness(0, 8, 0, 14);
        var news = new StackPanel();
        foreach (var (version, changes) in News(installed))
        {
            var head = Ui.Text(version, 14, FontWeights.SemiBold);
            head.Margin = new Thickness(0, news.Children.Count == 0 ? 0 : 10, 0, 3);
            news.Children.Add(head);
            foreach (var c in changes) news.Children.Add(Ui.Muted("•  " + c, 12.5));
        }
        var card = new Border { Child = new ScrollViewer { Content = news, MaxHeight = 230, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
        card.SetResourceReference(StyleProperty, "Card");

        var bar = Ui.Across(Ui.Button("Update", () => _ = GoAsync(), accent: true), Ui.Button("Not now", () => { GoOn = true; Close(); }));
        ((Button)bar.Children[0]).IsDefault = true;
        bar.HorizontalAlignment = HorizontalAlignment.Right;
        bar.Margin = new Thickness(0, 16, 0, 0);
        _status.Margin = new Thickness(0, 12, 0, 0);
        _status.Visibility = Visibility.Collapsed;
        Content = new StackPanel { Margin = new Thickness(26, 20, 26, 20), Children = { Ui.Text($"Update to Blimpstrap {Installation.Mine.ToString(3)}?", 22, FontWeights.Bold), text, card, _status, bar } };
        Chrome.Attach(this);
        Closing += (_, e) => e.Cancel = _busy;
    }

    /// <summary>What changed since the installed version, newest first.</summary>
    public static IEnumerable<(string Version, string[] Changes)> News(Version installed) =>
        ChangelogPage.Versions.Where(v => Version.Parse(v.Version) > new Version(installed.Major, installed.Minor, Math.Max(0, installed.Build)));

    private void Say(string text) { _status.Text = text; _status.Visibility = Visibility.Visible; }

    private async Task GoAsync()
    {
        if (LaunchController.RunningClients() > 0) { Say("Close Roblox first. The installed Blimpstrap is looking after it."); return; }
        _busy = true;
        IsEnabled = false;
        Say("Updating...");
        try
        {
            if (await Installation.CloseInstalledAsync(TimeSpan.FromSeconds(15)))
            {
                await Task.Run(() => Installation.Install());
                Updated = true;
            }
            else Say("Blimpstrap is still open in another window. Close it and press Update again.");
        }
        catch (Exception ex)
        {
            Logger.Write(ex, "The installed copy could not be updated");
            Say($"The update didn't work: {ex.Message}");
        }
        _busy = false;
        IsEnabled = true;
        if (Updated) Close();
    }
}
