using System.Windows;
using System.Windows.Media;

namespace Mimistrap.Loaders;

internal sealed class LegacyLoader : StyledLoader
{
    public LegacyLoader(LoaderOptions options, bool older)
        : base(options, 362, 132, ColorBrush(older ? 0xECE9D8 : 0xEEEEEE), caption: true)
    {
        if (older) FontFamily = new FontFamily("Tahoma");
        Place(AppIcon(), 20, 16, 32, 32);
        BuildTop = 0;
        Status.FontSize = older ? 12 : 13;
        Status.Foreground = Brushes.Black;
        Place(Status, 58, 23, 286, 21);
        Track(58, 51, 286, 16, fill: older ? BlockFill() : null);

        var cancel = older
            ? Cancel(new LinearGradientBrush(Colors.White, Color.FromRgb(232, 229, 216), 90),
                Brushes.Black, 12, ColorBrush(0x003C74))
            : Cancel(ColorBrush(0xFAFAFA), Brushes.Black, 12, ColorBrush(0x0078D4));
        Place(cancel, 270, 84, 74, 22);
    }

    private static DrawingBrush BlockFill()
    {
        var block = new GeometryDrawing(ColorBrush(0x269E28), null, new RectangleGeometry(new Rect(0, 0, 8, 12)));
        return new DrawingBrush(block)
        {
            TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(2, 2, 10, 16), Stretch = Stretch.None,
            AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top
        };
    }
}
