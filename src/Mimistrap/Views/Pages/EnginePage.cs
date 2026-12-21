using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class EnginePage : SettingsPage
{
    public override string Title => "Engine";
    public override string Glyph => "\uE9F5";

    public EnginePage(Settings settings) : base(settings, "") { }
}
