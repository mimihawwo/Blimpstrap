using System.Windows;
using System.Windows.Controls;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class AboutPage : SettingsPage
{
    public override string Title => "About";
    public override string Group => "App";
    public override string Glyph => "\uE946";

    public AboutPage(Settings settings) : base(settings, "", header: false)
    {
        Add(new SkyBanner("Blimpstrap", $"Roblox, set up your way.  Version {typeof(App).Assembly.GetName().Version!.ToString(3)}"));

        Section("New in this version");
        foreach (var (glyph, group, title, text) in new[]
        {
            ("\uE706", "Mods", "RoShade is back", "Eight presets and the dark blue menu, in one click on the ReShade page."),
            ("\uE768", "Play", "More when you launch", "Programs that open with Roblox, priority, and your own install folder during setup."),
            ("\uE7C1", "Game", "FastFlag profiles", "Save sets of flags and switch between them."),
            ("\uE790", "Look", "A new look", "Blimp colours, animations and this page. Click the blimp."),
        })
        {
            var badge = Look.Badge(glyph, group, 34);
            badge.Margin = new Thickness(0, 0, 14, 0);
            DockPanel.SetDock(badge, Dock.Left);
            var card = new Border { Child = new DockPanel { Children = { badge, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Ui.Text(title, 14, FontWeights.SemiBold), Ui.Muted(text) } } } } };
            card.SetResourceReference(StyleProperty, "Card");
            Add(card);
        }

        Section("Thanks to", "Blimpstrap uses work from these projects.");
        void Credit(string name, string what, string url) => Row(name, what, Ui.Button("Open", () => Ui.Open(url)), "credits licence license");
        Credit("Bloxstrap and Fishstrap", "Old icons, cursors, sounds and the idea of it all (MIT licence).", "https://github.com/bloxstraplabs/bloxstrap");
        Credit("Unishade", "Draws ReShade over the game (MIT licence).", "https://github.com/" + Shaders.Repo);
        Credit("ReShade", "Runs the effects (BSD 3-Clause licence).", "https://github.com/crosire/reshade");
        Credit("Fleasion", "Swaps game files while you play (GPL-3.0). A separate program.", "https://github.com/" + Fleasion.Repo);
        Credit("DiscordRichPresence", "Shows your game on Discord (MIT licence).", "https://github.com/Lachee/discord-rpc-csharp");

        Section("Legal");
        Row("Terms of use", "What you agreed to when you started this launcher.", Ui.Button("Read", () => TermsWindow.Read(Window.GetWindow(this)!)), "ban risk responsibility rules");
        Row("Not made by Roblox", "Blimpstrap is not affiliated with Roblox Corporation. The old Roblox logos, sounds and pictures belong to Roblox.");
    }
}
