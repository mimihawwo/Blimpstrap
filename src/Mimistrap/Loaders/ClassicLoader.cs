using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Mimistrap.Loaders;

internal sealed class ClassicLoader : StyledLoader
{
    public ClassicLoader(LoaderOptions options, bool dark)
        : base(options, 520, 320, dark ? ColorBrush(0x212326) : Brushes.White,
            outline: ColorBrush(dark ? 0x17181A : 0xB3B3B3))
    {
        Logo(AppIcon(), 214, 67, 92);
        Status.Foreground = dark ? Brushes.White : Brushes.Black;
        if (Title != "Roblox")
            Place(new TextBlock
            {
                Text = Title, FontSize = 14, Foreground = Status.Foreground,
                TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
            }, 30, 20, 460, 23);
        Status.FontSize = 15;
        Status.TextAlignment = TextAlignment.Center;
        Place(Status, 30, 199, 460, 24);

        Track(30, 242, 460, 20);
        var cancel = dark
            ? Cancel(ColorBrush(0x222222), ColorBrush(0xCCCCCC), 16, ColorBrush(0x686868))
            : Cancel(Brushes.White, ColorBrush(0x444444), 16, ColorBrush(0xB6B6B6));
        Place(cancel, 200, 270, 120, 34);
    }
}
