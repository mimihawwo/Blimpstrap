using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Mimistrap.Loaders;

internal sealed class VistaLoader : StyledLoader
{
    public VistaLoader(LoaderOptions options) : base(options, 350, 128, Brushes.White, caption: true)
    {
        Place(AppIcon(), 10, 10, 32, 32);
        BuildTop = 0;
        BuildColor = Brushes.Black;
        Status.FontSize = 16;
        Status.Foreground = ColorBrush(0x003399);
        Place(Status, 52, 10, 288, 46);
        Status.TextWrapping = TextWrapping.Wrap;
        Track(52, 61, 288, 15);
        Place(new Border
        {
            Background = ColorBrush(0xF0F0F0), BorderBrush = ColorBrush(0xDDDDDD),
            BorderThickness = new Thickness(0, 1, 0, 0)
        }, 0, 86, 350, 42);
        Place(Cancel(ColorBrush(0xFAFAFA), Brushes.Black, 12, ColorBrush(0x0078D4)), 269, 96, 70, 21);
    }
}
