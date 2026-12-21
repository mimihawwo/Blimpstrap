using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Mimistrap.Loaders;

internal sealed class GlassLoader : StyledLoader
{
    public GlassLoader(LoaderOptions options)
        : base(options, 500, 280, new LinearGradientBrush(
            Color.FromArgb(237, 31, 35, 44), Color.FromArgb(237, 21, 23, 30), 90),
            radius: 8, outline: ColorBrush(0x464952))
    {
        Foreground = BuildColor = Brushes.White;
        BuildTop = 22;
        Place(new TextBlock
        {
            Text = Title, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis
        }, 6, 3, 488, 18);
        Logo(AppIcon(), 210, 46, 80);
        Status.FontSize = 18;
        Status.TextAlignment = TextAlignment.Center;
        Place(Status, 16, 175, 468, 28);
        Track(33, 208, 434, 10, new SolidColorBrush(Color.FromArgb(22, 255, 255, 255)),
            ColorBrush(0x88BCFB), radius: 5);
        Place(Cancel(new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)), Brushes.White, 14),
            190, 235, 120, 29);
    }
}
