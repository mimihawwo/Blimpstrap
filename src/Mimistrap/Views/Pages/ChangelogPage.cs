using System.Windows;
using System.Windows.Controls;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class ChangelogPage : SettingsPage
{
    public override string Title => "Changelog";
    public override string Group => "App";
    public override string? ParentPage => "About";
    public override string Glyph => "\uE81C";

    public static readonly (string Version, string[] Changes)[] Versions =
    [
        ("0.11.0",
        [
            "BlimpShade: loads real ReShade inside Roblox with real D3D11 depth capture (requires a patched Roblox build; confirms once and resets automatically on Roblox updates). Includes 12 curated RoShade/Zeal presets (Depth Cinematic and Depth Glossy renamed to drop \"(no Vividity)\").",
            "ReShade keybinds changed inside ReShade are kept across launches instead of resetting to defaults. MSAA is automatically turned off on launch while ReShade is active so depth capture stays direct, without changing your saved MSAA choice.",
            "Old joining screens are back, right over Roblox's own while a game loads: 2015 to 2017, 2018 to 2020 and 2021 to 2025, with the name and picture of the game. They don't need Fleasion, stay over shaded Roblox loading screens until the game is ready, and keep checking while Alt+Tabbed.",
            "The wide top bar from 2015 to 2020 uses Roblox's real 2020 buttons with a dark strip behind them. It hides in Roblox's menus, while loading, and when Alt+Tabbed. It needs Fleasion.",
            "The Escape menu from 2015 to 2020 is included as a drawn overlay, but is currently broken/rough around the edges (it works, with visual quirks). Its shade now uses four border strips so the Settings text and buttons stay bright and readable, and detection works under ReShade.",
            "Overlays now show up in screenshots and recordings (switched to Windows Graphics Capture).",
            "The \"Ouch\" death sound was not put in place. Fixed.",
            "Fleasion needs no setup anymore. Turn it on once, pick your old menus, done. Blimpstrap starts it without a window or an icon next to the clock, gives it the right flags, and closes it together with Roblox. The official app is still there as a choice.",
            "Fleasion is off until you turn it on, and first tells you clearly that it can get your account banned. If you had it on before, you are asked once.",
            "If Roblox kicks you while Fleasion is on (error 268), or Fleasion can't reach a new version of Roblox, Blimpstrap starts Roblox without it until one of the two gets an update.",
            "More old looks on the Mods page: the red flash when hurt, the Inspect window, the shop button, chat without the Global tab, and green play buttons for Roblox's Classic theme.",
            "The old Escape menu, top bar, leaderboard, chat bar and Home screen missed some flags, so some accounts would still have seen parts of the new ones. They are complete now, also if you picked them before.",
            "The Roblox logo opens the whole 2020 side menu when you click it. Before, only the thin strip on the left came up. The question Roblox asks before it closes has readable buttons with that menu.",
            "Pick a year on the Mods page, and all old menus change to it in one click. Single things can still be changed below, and every look has a picture now.",
            "Sliders are straight again, with their number right next to them.",
            "Texture quality on the Fast Flags page. The graphics quality never controlled textures, so they could stay blurry at the highest level.",
            "Old menus did nothing when Fleasion was still open from the last game, because it never got your new choices. Fixed.",
            "Graphics quality and other Fast Flags could get lost while Fleasion was on. They are written again after it has started.",
            "The picture of the 2006 cursor has the right shape now, and the hide-GUI setting explains that Ctrl+Shift+G/B/C/N requires joining the Corestrap group.",
        ]),
        ("0.10.4",
        [
            "Opening Blimpstrap first asks what you want: launch Roblox, or open the settings. The blimp flies behind it.",
            "Shaders only cover the game. The title bar, its buttons and the Windows taskbar stay as they are.",
            "The picture was 8 pixels too low, and cut off at the bottom, after Roblox was maximized while the shaders were on. Fixed.",
            "Glossy and Very Glossy look much better: lamps and people reflect on the floor, the floor keeps its own pattern, and corners get soft shadows. Glossy is the one a new installation starts with.",
            "The bottom of the game no longer hides behind the taskbar when the Roblox window is too tall for the screen.",
            "Reflections jump much less when you turn the camera, and they are sharper. The depth they need is still guessed from the picture, so they are not perfect.",
            "Buttons and text of the game no longer glow like lamps in the glossy presets, and the colours are calmer.",
            "Less stutter with shaders: Roblox gets a frame rate limit that fits your screen while they are on, and your own limit comes back afterwards. You can change it on the ReShade page.",
            "The RoShade presets are up to twice as fast, because one light effect does what five heavy ones did. Presets you changed yourself stay as they are.",
            "The shader menu looks exactly like the old RoShade menu: its real blue, dark panels, round corners and font.",
            "Cinematic is new and runs much smoother: warm light, soft shadows, and only what is far away gets a little soft. No more flash when you pick it.",
        ]),
        ("0.10.3",
        [
            "Blimpstrap updates itself when you start Roblox, from a shortcut or from the website, and then the game opens. Under Settings you can choose to be asked first, or turn it off.",
            "The About page shows your version and can check for a newer one.",
            "Blimpstrap tells you when Play on the website can't work because the launcher it opens was deleted, and fixes it with one click.",
        ]),
        ("0.10.2",
        [
            "Blimpstrap is on GitHub, and finds its own updates there. Nothing is installed without asking, and you can turn it off under Settings.",
            "Blimpstrap is one file now, and needs nothing else installed.",
        ]),
        ("0.10.1",
        [
            "Opening a newer Blimpstrap asks to update the installed one, shows what is new, and then continues in the updated one.",
            "An update never replaces only half of the files when Blimpstrap is still open.",
            "The opening scene fits a maximized window instead of being blown up.",
        ]),
        ("0.10.0",
        [
            "Roblox versions: install older builds back to April 2024 from a list, by name or by link, and choose which one every shortcut and Play button starts.",
            "Builds you pick stay installed until you remove them. \"Always the newest\" is still the default.",
            "The launch window can show the build's name (version-...) instead of its number.",
        ]),
        ("0.9.1",
        [
            "The folder you pick is exactly the folder that is used, also on a whole drive or next to other programs. What is already installed stays where it is.",
            "Uninstalling only deletes the Roblox versions Blimpstrap installed itself.",
            "The \"ouch\" death sound, next to \"oof\".",
            "Shaders: depth is only worked out when a preset uses it, which leaves more of the graphics card for the game, and there is a choice between picture and speed.",
            "Unishade stays out of sight: no window, no icon next to the clock and no numbers in the corner.",
            "Discord shows Roblox from the start. While Blimpstrap is open too, both are on one card.",
            "The Glossy presets have real reflections and shadows.",
        ]),
        ("0.9.0",
        [
            "Old menu fonts, which work without Fleasion, and an older Home screen, which needs it.",
            "Roblox's own emoji and sky have a picture again, also before Roblox is installed.",
        ]),
        ("0.8.1",
        [
            "Blimpstrap installs right into the folder you choose, without an extra Blimpstrap folder in it.",
            "Uninstalling leaves the folder you chose, and everything else in it, alone.",
        ]),
        ("0.8.0",
        [
            "Blimpstrap has its own title bar, and opens where you closed it, also when it filled the screen.",
            "Nine colour themes and your own background picture, under Appearance.",
            "While Roblox loads, the blimp flies in a circle instead of back and forth.",
            "ReShade: buttons and keys to open the menu and to turn the shaders on and off, an Uninstall button, and a choice between Mimi's version and the official one.",
            "Fleasion: an Uninstall button and a choice between the official version and Mimi's.",
            "Choose between Roblox's title bar and the one from Windows, under Roblox settings (needs Fleasion).",
            "Sharp cursor pictures, a smoother 2013 cursor, and pictures for the Windows 10 and Windows 8 emoji.",
            "Alt+Tab no longer draws a frame around things.",
        ]),
        ("0.7.0",
        [
            "The terms come first, then the opening scene. The setup can install and start Roblox.",
            "Blimpstrap is installed in the folder you choose.",
            "The blimp turns like a real one.",
            "Clean pictures of the avatar editor, and the old tool bar.",
        ]),
        ("0.6.0",
        [
            "Categories in the order you know from Bloxstrap.",
            "Pictures of old menus, cursors, emoji and skies before you pick them.",
            "A new Fast Flag Editor, and graphics quality up to 21.",
            "The sky of the launch window can follow the time of day.",
            "Discord can show that you are customizing Blimpstrap.",
        ]),
        ("0.5.0", ["Install and uninstall, shortcut switches, Roblox's own settings, fonts and the blimp launch window."]),
        ("0.4.0", ["Blimpstrap's own look, animations and the About page."]),
    ];

    public ChangelogPage(Settings settings) : base(settings, "What is new in each version.")
    {
        foreach (var (version, changes) in Versions)
        {
            Section("Version " + version);
            var list = new StackPanel();
            foreach (var change in changes)
            {
                var dot = Ui.Text("•");
                dot.Margin = new Thickness(0, 0, 10, 0);
                DockPanel.SetDock(dot, Dock.Left);
                list.Children.Add(new DockPanel { Margin = new Thickness(0, 3, 0, 3), Children = { dot, Ui.Text(change, 13.5) } });
            }
            var card = new Border { Child = list };
            card.SetResourceReference(StyleProperty, "Card");
            Add(card);
        }
    }
}
