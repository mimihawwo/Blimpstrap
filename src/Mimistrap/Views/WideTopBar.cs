using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mimistrap.Views;

/// <summary>
/// The top bar of 2015 to 2020. Its buttons are Roblox's own: the bar of 2020 with the three lines in place of the logo, see <see cref="Core.ModPresets"/>.
/// Only the dark strip behind them is drawn. In Roblox's units, from TopBar/Constants and a screenshot: the first button is 32 x 32
/// at (16, 4) with a picture of 24 x 24 in its middle, the chat button follows at (60, 4).
/// </summary>
public static class WideTopBar
{
    public const int Height = 36, IconSize = 24, BaseSize = 32;
    private const double Darkness = 0.4;
    private const double IconX = 20, IconY = 8;
    /// <summary>The part that is looked at.</summary>
    public const double LookX = 16, LookY = 4, LookWidth = 80, LookHeight = 32;

    // the lines are 3 of 25 high, 9 apart, in a picture that is 32 wide and made 24 wide
    private const double Shrink = IconSize / 32.0, FirstLine = IconY + (IconSize - 25 * Shrink) / 2 + 1 * Shrink, LineStep = 9 * Shrink, LineHeight = 3 * Shrink;
    private static readonly Rect ChatBubble = new(65, 10, 23, 16);

    /// <summary>Roblox's three lines as large as its logo. The same picture for every size, so they are at the same place.</summary>
    public static byte[] LinesInsteadOfLogo(byte[] hamburger, int times)
    {
        var lines = BitmapFrame.Create(new MemoryStream(hamburger), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        double height = IconSize * times * (double)lines.PixelHeight / lines.PixelWidth;
        return Picture(IconSize * times, dc =>
        {
            var group = new DrawingGroup();
            RenderOptions.SetBitmapScalingMode(group, BitmapScalingMode.HighQuality);
            group.Children.Add(new ImageDrawing(lines, new Rect(0, (IconSize * times - height) / 2, IconSize * times, height)));
            dc.DrawDrawing(group);
        });
    }

    /// <summary>In place of the dark square behind each button.</summary>
    public static byte[] Nothing(int times) => Picture(BaseSize * times, _ => { });

    private static byte[] Picture(int size, Action<DrawingContext> draw)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) draw(dc);
        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        var stream = new MemoryStream();
        png.Save(stream);
        return stream.ToArray();
    }

    /// <summary>The three white lines with something darker below each of them. Gone in Roblox's menus, on loading screens and in games that hide the bar.</summary>
    /// <param name="p">The part from <see cref="LookX"/> and <see cref="LookY"/>.</param>
    /// <param name="strip">Our strip is on it. Its holes can cut a line's edge by a part of a pixel.</param>
    public static bool IsThere(ScreenPicture p, double scale, bool strip = false)
    {
        for (int i = 0; i < 3; i++)
        {
            double line = FirstLine + i * LineStep;
            int on = Brightness(p, scale, line + LineHeight / 2), below = 255;
            // the shadow is right below the line, also in front of a white sky
            for (double y = line + LineHeight; y <= line + LineHeight + 2.5; y += 0.5 / scale) below = Math.Min(below, Brightness(p, scale, y));
            if (!strip && (on < 222 || on - below < 30)) return false;
            if (!strip) continue;
            // our holes alone would be white in front of something white, so the lines must be brighter than what is behind them, or have their shadow
            int gap = Brightness(p, scale, line + LineHeight + 3.3);
            if (on < 195 || on - gap / (1 - Darkness) < 30 && !(gap > 60 && below < gap * 0.9)) return false;
        }
        return true;
    }

    /// <summary>How bright the darker pixels of a row of the lines are. The mouse pointer may hide a few.</summary>
    private static int Brightness(ScreenPicture p, double scale, double y)
    {
        int row = Math.Clamp((int)((y - LookY) * scale), 0, p.Height - 1);
        var values = new List<int>();
        for (int x = (int)((IconX + 4 - LookX) * scale); x < (int)((IconX + IconSize - 4 - LookX) * scale) && x < p.Width; x++)
            values.Add(ScreenPicture.Split(p[x, row]) is var (r, g, b) ? Math.Min(r, Math.Min(g, b)) : 0);
        values.Sort();
        return values.Count == 0 ? 0 : values[values.Count / 4];
    }

    /// <summary>The chat button is there and filled with white. Games can turn it off.</summary>
    /// <param name="covered">The strip lies over it, because it was not there before.</param>
    public static bool HasChat(ScreenPicture p, double scale, bool covered = false)
    {
        int all = 0, white = 0;
        for (double y = ChatBubble.Y + 2; y < ChatBubble.Y + 4; y += 1 / scale)
            for (double x = ChatBubble.X + 2; x < ChatBubble.Right - 2; x += 1 / scale, all++)
                if ((int)((x - LookX) * scale) is var px && (int)((y - LookY) * scale) is var py && px < p.Width && py < p.Height
                    && ScreenPicture.Split(p[px, py]) is var (r, g, b) && Math.Min(r, Math.Min(g, b)) >= (covered ? 222 * (1 - Darkness) : 222)) white++;
        return white >= all * 0.8;
    }

    /// <summary>The strip leaves out the icons, because they used to be white on top of it.</summary>
    /// <param name="width">In Roblox's units.</param>
    public static FrameworkElement Strip(double width, bool chat)
    {
        var shape = Geometry.Combine(new RectangleGeometry(new Rect(0, 0, width, Height)), Geometry.Empty, GeometryCombineMode.Union, null);
        void Cut(Geometry g) => shape = Geometry.Combine(shape, g, GeometryCombineMode.Exclude, null);
        for (int i = 0; i < 3; i++) Cut(new RectangleGeometry(new Rect(IconX + 1.5, FirstLine + i * LineStep, IconSize - 3, LineHeight), 0.5, 0.5));
        if (chat)
        {
            Cut(new RectangleGeometry(ChatBubble, 1.5, 1.5));
            Cut(Geometry.Parse("M71,25.5 L82,25.5 L76.5,31 Z"));
        }
        // always 36 high inside, however large the window is in pixels
        return new Viewbox { Stretch = Stretch.Fill, Child = new System.Windows.Shapes.Path { Data = shape, Width = width, Height = Height, Fill = new SolidColorBrush(Color.FromArgb((byte)(255 * Darkness), 0, 0, 0)) } };
    }
}
