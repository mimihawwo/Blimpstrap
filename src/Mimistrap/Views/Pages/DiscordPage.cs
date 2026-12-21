using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class DiscordPage : SettingsPage
{
    public override string Title => "Discord";
    public override string Group => "Main";
    public override string? ParentPage => "Integrations";
    public override string Glyph => "\uE8F2";

    private readonly TextBlock _app = Ui.Text("", 13, FontWeights.SemiBold), _creator = Ui.Text("", 13), _time = Ui.Text("00:12 elapsed", 13);
    private readonly TextBlock _badge = Ui.Muted("");
    private readonly StackPanel _buttons = new() { Margin = new Thickness(0, 10, 0, 0) };
    private readonly Border _card = new() { Width = 330, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(14), Margin = new Thickness(0, 4, 0, 6), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1) };

    public DiscordPage(Settings settings) : base(settings, "What your friends see on Discord while you play.")
    {
        Section("Status");
        Choice("Show on Discord", "Roblox looks like the normal game. Blimpstrap adds a small badge.",
            new[] { ("Off", "Nothing"), ("Roblox", "Roblox"), ("Mimistrap", "Roblox with a Blimpstrap badge") },
            () => Settings.DiscordMode, v => { Settings.DiscordMode = v; Refresh(); }, "rpc rich presence branding");
        Opt("Who made the game", "", () => Settings.ShowGameCreator, v => Settings.ShowGameCreator = v);
        Opt("Time played", "", () => Settings.ShowElapsedTime, v => Settings.ShowElapsedTime = v);
        Opt("Game icon", "", () => Settings.ShowGameIcon, v => Settings.ShowGameIcon = v);
        Opt("\"See game page\" button", "", () => Settings.ShowGamePageButton, v => Settings.ShowGamePageButton = v);

        _card.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
        _card.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
        var icon = new Border { Width = 60, Height = 60, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 12, 0), Child = new Image { Source = Loaders.IconLibrary.Load("late-2015"), Width = 40 } };
        icon.SetResourceReference(Border.BackgroundProperty, "ControlFillColorSecondaryBrush");
        _card.Child = new StackPanel { Children = { Ui.Muted("Preview"), Ui.Across(icon, new StackPanel { Children = { _app, Ui.Text("Example game", 13), _creator, _time, _badge } }), _buttons } };
        Add(_card);

        Input("Discord application ID", "Needed for the status to work. Create an application named \"Roblox\" at discord.com/developers, add images named \"roblox\" and \"mimistrap\", and paste its ID here.",
            () => Settings.DiscordAppId, v => { Settings.DiscordAppId = v; Refresh(); }, 210, "client setup");
        Refresh();
    }

    private void Opt(string title, string help, Func<bool> get, Action<bool> set) =>
        Toggle(title, help, get, v => { set(v); Refresh(); }, "discord rpc presence");

    private void Refresh()
    {
        _app.Text = "Playing Roblox";
        _creator.Text = "by Example studio";
        _creator.Visibility = Vis(Settings.ShowGameCreator);
        _time.Visibility = Vis(Settings.ShowElapsedTime);
        _badge.Text = Settings.DiscordMode == "Mimistrap" ? "Badge: Launched with Blimpstrap" : "";
        _badge.Visibility = Vis(_badge.Text.Length > 0);
        _card.Opacity = Settings.DiscordMode == "Off" || Settings.DiscordAppId.Length == 0 ? 0.4 : 1;
        _buttons.Children.Clear();
        if (Settings.ShowGamePageButton) _buttons.Children.Add(Fake("See game page"));
    }

    private static Visibility Vis(bool on) => on ? Visibility.Visible : Visibility.Collapsed;

    private static Border Fake(string text)
    {
        var t = Ui.Text(text, 12);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        var b = new Border { Child = t, Padding = new Thickness(6), Margin = new Thickness(0, 4, 0, 0), CornerRadius = new CornerRadius(4) };
        b.SetResourceReference(Border.BackgroundProperty, "ControlFillColorSecondaryBrush");
        return b;
    }
}
