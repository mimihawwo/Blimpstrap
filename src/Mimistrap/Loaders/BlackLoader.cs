using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Path = System.Windows.Shapes.Path;

namespace Mimistrap.Loaders;

internal sealed class BlackLoader : StyledLoader
{
    public BlackLoader(LoaderOptions options)
        : base(options, 576, 482, Brushes.Black, radius: 8, outline: ColorBrush(0x45474C))
    {
        Foreground = BuildColor = Brushes.White;
        BuildTop = 9;
        // The reference keeps its white tile even with Late 2015 selected for the window.
        if (IconLibrary.IsDefault(options.Icon))
        {
            var tile = new Path
            {
                Fill = Brushes.White, Data = Geometry.Parse("M0,0 H200 V200 H0 Z M72,72 H128 V128 H72 Z"),
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(15)
            };
            Logo(new Grid { Children = { tile } }, 188, 88, 200);
        }
        else Logo(AppIcon(), 165, 65, 246);

        Track(1, 391, 574, 6, ColorBrush(0x28292B), Brushes.White);
        Place(new Border { Background = ColorBrush(0x16181B), CornerRadius = new CornerRadius(0, 0, 7, 7) },
            1, 397, 574, 84);
        Place(new TextBlock
        {
            Text = Title == "Roblox" ? "ROBLOX" : Title, FontFamily = new FontFamily("Arial Black"),
            FontSize = 22, TextTrimming = TextTrimming.CharacterEllipsis
        }, 29, 423, 177, 34);
        Status.FontSize = 13;
        Status.Foreground = ColorBrush(0xCED0D6);
        Status.TextAlignment = TextAlignment.Right;
        Place(Status, 212, 427, 250, 22);
        Place(Cancel(ColorBrush(0x2C2F36), Brushes.White, 14), 480, 417, 64, 38);
    }
}
