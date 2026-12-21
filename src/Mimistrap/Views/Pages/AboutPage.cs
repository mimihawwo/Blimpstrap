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
        Add(new SkyBanner("Blimpstrap", $"Roblox, set up your way.  Version {typeof(App).Assembly.GetName().Version!.ToString(3)}", settings.SkyColors));

        Section("New in this version");
        foreach (var (glyph, group, title, text) in new[]
        {
            ("\uE71B", "Play", "Shortcuts with one switch", "On the desktop, in the Start menu, or straight into a game with its own picture."),
            ("\uE790", "Look", "Blimp sky", "This sky as a launch window, in seven colours. Pick it under Launch window."),
            ("\uE8D2", "Mods", "Any font in Roblox", "See a sample first, then use a font from your PC or your own file."),
            ("\uE9E9", "Game", "Roblox settings", "Frame rate limit, volume, mouse, text size and more, without starting a game."),
            ("\uE74D", "App", "Install and uninstall", "Blimpstrap is in Windows' list of apps now, and leaves cleanly."),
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
        Credit("Bloxstrap and Fishstrap", "Old icons, cursors, sounds, how Roblox's own settings work, and the idea of it all (MIT licence).", "https://github.com/bloxstraplabs/bloxstrap");
        Credit("Unishade", "Draws ReShade over the game (MIT licence).", "https://github.com/" + Shaders.Repo);
        Credit("ReShade", "Runs the effects (BSD 3-Clause licence).", "https://github.com/crosire/reshade");
        Credit("Fleasion", "Swaps game files while you play (GPL-3.0). A separate program.", "https://github.com/" + Fleasion.Repo);
        Credit("DiscordRichPresence", "Shows your game on Discord (MIT licence).", "https://github.com/Lachee/discord-rpc-csharp");

        Section("Legal");
        Row("Terms of use", "What you agreed to when you started this launcher.", Ui.Button("Read", () => TermsWindow.Read(Window.GetWindow(this)!)), "ban risk responsibility rules");
        Row("Not made by Roblox", "Blimpstrap is not affiliated with Roblox Corporation. The old Roblox logos, sounds and pictures belong to Roblox.");
    }
}
