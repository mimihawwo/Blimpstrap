using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class ModsPage : SettingsPage
{
    public override string Title => "Mods";
    public override string Glyph => "\uE7FC";

    public ModsPage(Settings settings) : base(settings, "") { }
}
