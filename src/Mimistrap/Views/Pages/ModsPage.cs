using System.Windows.Controls;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class ModsPage : SettingsPage
{
    public override string Title => "Mods";
    public override string Group => "Mods";
    public override string Glyph => "\uE7FC";
    private const string Notice = "https://devforum.roblox.com/t/5027773";

    public ModsPage(Settings settings) : base(settings, "Replaces Roblox files such as sounds, cursors and textures with your own.")
    {
        Row("Mods can cost you your account", "On 11 December 2026 Roblox said that replacing its files, including cursors, fonts and menus, breaks its Terms of Use. That is why mods are off by default.",
            Ui.Button("Read the notice", () => Ui.Open(Notice)), "ban terms rules warning");

        Section("Mods folder");
        var box = new CheckBox { Style = (System.Windows.Style)System.Windows.Application.Current.Resources["Switch"], IsChecked = Settings.ApplyModifications };
        box.Click += (_, _) =>
        {
            if (box.IsChecked == true && !Ui.Confirm("Roblox says that replacing its files breaks its Terms of Use, and it can act against accounts that do it.\n\nTurn mods on anyway?"))
                box.IsChecked = false;
            Settings.ApplyModifications = box.IsChecked == true;
        };
        Row("Use files from the Mods folder", "Files are copied over Roblox's own on launch. Turn this off and the originals come back on the next launch.", box, "textures cursor font sound oof skybox");
        Row("Mods folder", "Use the same folders as Roblox, for example content\\sounds.", Ui.Button("Open folder", () => { Paths.EnsureCreated(); Ui.Open(Paths.Modifications); }));
    }
}
