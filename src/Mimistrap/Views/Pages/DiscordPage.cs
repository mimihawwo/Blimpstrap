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

    private readonly TextBlock _creator = Ui.Text("by Example studio", 13), _time = Ui.Text("00:12 elapsed", 13), _badge = Ui.Muted("Launched with Blimpstrap");
    private readonly Border _game, _editor, _button = Fake("See game page");
    private readonly List<SettingRow> _details = new();

    public DiscordPage(Settings settings) : base(settings, "What your friends see on your profile.")
    {
        Section("While you play");
        Choice("Show game activity", "",
            new[] { ("Off", "Nothing"), ("Roblox", "Roblox"), ("Mimistrap", "Roblox with a Blimpstrap badge") },
            () => Settings.DiscordMode, v => { Settings.DiscordMode = v; Refresh(); }, "rpc rich presence branding discord");
        Opt("Who made the game", () => Settings.ShowGameCreator, v => Settings.ShowGameCreator = v);
        Opt("Time played", () => Settings.ShowElapsedTime, v => Settings.ShowElapsedTime = v);
        Opt("Game icon", () => Settings.ShowGameIcon, v => Settings.ShowGameIcon = v);
        Opt("\"See game page\" button", () => Settings.ShowGamePageButton, v => Settings.ShowGamePageButton = v);
        _game = Add(Card("Playing", "late-2015", [Ui.Text("Roblox", 13, FontWeights.SemiBold), Ui.Text("Example game", 13), _creator, _time, _badge], _button));

        Section("While you are in Blimpstrap");
        Toggle("Show that you are customizing", "",
            () => Settings.DiscordWhileEditing, v => { Settings.DiscordWhileEditing = v; Refresh(); }, "discord rpc presence competing settings")
            .Help("While Roblox is open this says \"Competing in Blimpstrap\" instead of \"Playing\", so your game keeps its own place on your profile. Discord decides which one is on top.");
        _editor = Add(Card("Playing, or Competing in while Roblox is open", "mimistrap", [Ui.Text("Blimpstrap", 13, FontWeights.SemiBold), Ui.Text("Customizing Blimpstrap", 13), Ui.Text("On the Mods page", 13)], null));

        Section("Connect to Discord", "Discord only shows a status that belongs to an application. Each one takes a minute to make and is free.");
        Row("Make the applications", "Make one called Roblox and one called Blimpstrap. Under Rich Presence, add pictures named \"roblox\" and \"blimpstrap\". Then copy each Application ID.",
            Ui.Button("Open Discord", () => Ui.Open("https://discord.com/developers/applications")), "developer portal client id setup");
        Input("ID of \"Roblox\"", "", () => Settings.DiscordAppId, v => { Settings.DiscordAppId = v; Refresh(); }, 210, "client application id");
        Input("ID of \"Blimpstrap\"", "", () => Settings.DiscordEditorAppId, v => { Settings.DiscordEditorAppId = v; Refresh(); }, 210, "client application id");
        Refresh();
    }

    private void Opt(string title, Func<bool> get, Action<bool> set) => _details.Add(Toggle(title, "", get, v => { set(v); Refresh(); }, "discord rpc presence"));

    private void Refresh()
    {
        foreach (var row in _details) row.Shown = Settings.DiscordMode != "Off";
        _game.Visibility = Vis(Settings.DiscordMode != "Off");
        _creator.Visibility = Vis(Settings.ShowGameCreator);
        _time.Visibility = Vis(Settings.ShowElapsedTime);
        _badge.Visibility = Vis(Settings.DiscordMode == "Mimistrap");
        _button.Visibility = Vis(Settings.ShowGamePageButton);
        _editor.Visibility = Vis(Settings.DiscordWhileEditing);
        // pale while nothing can be shown yet
        _game.Opacity = Settings.DiscordAppId.Length == 0 ? 0.45 : 1;
        _editor.Opacity = EditorPresence.Wanted(Settings) ? 1 : 0.45;
    }

    private static Visibility Vis(bool on) => on ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Looks like the card on a Discord profile.</summary>
    private static Border Card(string head, string icon, UIElement[] lines, Border? button)
    {
        var picture = new Border { Width = 60, Height = 60, CornerRadius = new CornerRadius(8), VerticalAlignment = VerticalAlignment.Top, Child = new Image { Source = Loaders.IconLibrary.Load(icon), Width = 42 } };
        picture.SetResourceReference(Border.BackgroundProperty, "ControlFillColorSecondaryBrush");
        var text = new StackPanel();
        foreach (var line in lines) text.Children.Add(line);
        var title = Ui.Muted(head);
        title.Margin = new Thickness(0, 0, 0, 8);
        var across = Ui.Across(picture, text);
        text.Margin = new Thickness(12, 0, 0, 0);
        var body = new StackPanel { Children = { title, across } };
        if (button is not null) body.Children.Add(button);
        var card = new Border { Child = body, Width = 330, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(14), Margin = new Thickness(0, 4, 0, 6), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1) };
        card.SetResourceReference(Border.BackgroundProperty, "CardBackgroundFillColorDefaultBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
        return card;
    }

    private static Border Fake(string text)
    {
        var t = Ui.Text(text, 12);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        var b = new Border { Child = t, Padding = new Thickness(6), Margin = new Thickness(0, 12, 0, 0), CornerRadius = new CornerRadius(4) };
        b.SetResourceReference(Border.BackgroundProperty, "ControlFillColorSecondaryBrush");
        return b;
    }
}
