using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Mimistrap.Loaders;

internal sealed class TerminalLoader : StyledLoader
{
    private readonly TextBlock _percentage = new();

    public TerminalLoader(LoaderOptions options)
        : base(options, 800, 520, Brushes.Black, radius: 8, outline: ColorBrush(0x484848))
    {
        Foreground = BuildColor = ColorBrush(0xF2F2F2);
        BuildTop = 498;
        var caption = ColorBrush(0x1F1F1F);
        Place(new Border { Background = caption, CornerRadius = new CornerRadius(7, 7, 0, 0) }, 1, 1, 798, 39);
        Place(new Border { Background = Brushes.Black, CornerRadius = new CornerRadius(8, 8, 0, 0) }, 12, 8, 200, 32);
        Place(AppIcon(), 21, 16, 16, 16);
        Place(new TextBlock { Text = Title, FontFamily = FontFamily, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis },
            45, 15, 158, 20);
        var close = Cancel(caption, Brushes.White, 16);
        close.Content = "×";
        System.Windows.Automation.AutomationProperties.SetName(close, "Close");
        Place(close, 756, 3, 40, 34);

        // These are display strings only. No shell, subprocess or input prompt.
        FontFamily = new FontFamily("Cascadia Mono, Consolas");
        FontSize = 16;
        Place(new TextBlock { Text = "Windows PowerShell" }, 12, 52, 776, 22);
        Place(new TextBlock { Text = "PS> ./Blimpstrap.exe" }, 12, 94, 776, 22);
        Place(Status, 12, 136, 776, 22);
        Rail.SetLayers(
            new TextBlock { Text = new string('░', 50), Foreground = ColorBrush(0x808080) },
            new TextBlock { Text = new string('█', 50) });
        // Let the actual glyph advance determine the track length at each DPI.
        _percentage.Margin = new Thickness(12, 0, 0, 0);
        Place(new StackPanel { Orientation = Orientation.Horizontal, Children = { Rail, _percentage } },
            12, 161, 776, 22);
        var cancel = Cancel(Brushes.Black, Foreground, 16);
        cancel.Content = "[ Cancel ]";
        Place(cancel, 6, 201, 111, 28);
    }

    public override void SetProgress(double? value)
    {
        base.SetProgress(value);
        _percentage.Text = value is double n ? $"{Math.Clamp(n, 0, 1) * 100:0}%" : "";
    }
}
