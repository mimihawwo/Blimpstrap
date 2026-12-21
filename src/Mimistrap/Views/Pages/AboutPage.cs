using System.Windows;
using System.Windows.Controls;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class AboutPage : SettingsPage
{
    public override string Title => "About";
    public override string Group => "App";
    public override string Glyph => "\uE946";

    private readonly UpdateRow _update;
    public override void OnShown() => _update.Show();

    public AboutPage(Settings settings) : base(settings, "", header: false)
    {
        Add(new SkyBanner("Blimpstrap", $"Roblox, set up your way.  Version {typeof(App).Assembly.GetName().Version!.ToString(3)}", () => settings.SkyPalette));

        Section("Made by");
        var face = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(20), Child = new TextBlock { Text = "M", FontSize = 19, FontWeight = FontWeights.Bold, Foreground = System.Windows.Media.Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        face.SetResourceReference(Border.BackgroundProperty, "AccentFillColorDefaultBrush");
        face.Margin = new Thickness(0, 0, 14, 0);
        DockPanel.SetDock(face, Dock.Left);
        var mimi = new Border { Child = new DockPanel { Children = { face, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Ui.Text("Mimi", 15, FontWeights.SemiBold), Ui.Muted("Creator of Blimpstrap") } } } } };
        mimi.SetResourceReference(StyleProperty, "Card");
        Add(mimi);
        _update = new UpdateRow(Row("Version", "", Ui.Button("Check now", () => { }), "update new version online up to date"), this);
        Link("Changelog", "What is new in each version.", "Changelog", "new version update news history");

        Row("Source code and downloads", "Also the place to report a problem.", Ui.Button("GitHub", () => Ui.Open("https://github.com/" + SelfUpdate.Repo)), "github issue bug report release");

        Section("Thanks to", "Blimpstrap uses work from these projects.");
        void Credit(string name, string what, string url) => Row(name, what, Ui.Button("Open", () => Ui.Open(url)), "credits licence license");
        Credit("Bloxstrap and Fishstrap", "Old icons, cursors, sounds, how Roblox's own settings work, and the idea of it all (MIT licence).", "https://github.com/bloxstraplabs/bloxstrap");
        Credit("Unishade", "Draws ReShade over the game (MIT licence).", "https://github.com/" + Shaders.Repo);
        Credit("Roblox Version Archive", "The names of recent Roblox builds (Apache 2.0 licence).", "https://github.com/" + Builds.ArchiveRepo);
        Credit("ReShade", "Runs the effects (BSD 3-Clause licence).", "https://github.com/crosire/reshade");
        Credit("Fleasion", "Swaps game files while you play (GPL-3.0). A separate program.", "https://github.com/" + Fleasion.Repo);

        Section("Legal");
        Row("Terms of use", "What you agreed to when you started this launcher.", Ui.Button("Read", () => TermsWindow.Read(Window.GetWindow(this)!)), "ban risk responsibility rules");
        Row("Not made by Roblox", "Blimpstrap is not affiliated with Roblox Corporation. The old Roblox logos, sounds and pictures belong to Roblox.");
    }
}
