using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Mimistrap.Views;

/// <summary>
/// With the side menu of 2020, Roblox asks "New to the Roblox App" before it closes, but the names on its two buttons are broken:
/// tiny letters, cut off at the corner. Both buttons are drawn again on top. In Roblox's units, from UIBlox EducationalModal and ButtonStack
/// (client 0.751) and a screenshot: a panel of 540 x 392 in the middle, with two buttons of 240 x 32, 24 from its sides and 28 from its lower edge.
/// </summary>
public static class ClosingQuestion
{
    public const double PanelWidth = 540, PanelHeight = 392, PictureHeight = 200;
    /// <summary>The part of the panel that is drawn again.</summary>
    public const double Top = 322, Height = 48;
    private const double Side = 24, ButtonTop = 332, ButtonWidth = 240, ButtonHeight = 32, SecondButton = Side + ButtonWidth + 12;
    private const int Panel = 0x272930, Light = 0xF7F7F8, Line = 0xD5D7DD;
    /// <summary>CoreScripts.InGameMenu.ExitModal.ActionExit and ActionHome.</summary>
    public const string Close = "Close Roblox", Home = "Back to Home";

    /// <summary>Needs the exact colours of the panel and of both buttons, and nothing in the middle of them: with names that work, it is left alone.</summary>
    /// <param name="p">The panel below its picture, from <see cref="PictureHeight"/> on.</param>
    public static bool IsThere(ScreenPicture p, double scale)
    {
        bool Flat(double x, double y, double w, double h, int colour)
        {
            int all = 0, same = 0;
            for (double py = y; py < y + h; py += 1 / scale)
                for (double px = x; px < x + w; px += 2 / scale, all++)
                    if ((int)(px * scale) is var ix && (int)((py - PictureHeight) * scale) is var iy && ix < p.Width && iy < p.Height && Near(p[ix, iy], colour)) same++;
            return same >= all * 0.97; // the mouse pointer may be on it
        }
        bool Edge(double x)
        {
            for (double px = x - 1.5; px <= x + 1.5; px += 0.5 / scale)
                if ((int)(px * scale) is var ix && ix >= 0 && ix < p.Width && Near(p[ix, (int)((ButtonTop + 16 - PictureHeight) * scale)], Line)) return true;
            return false;
        }
        return p.Width >= (int)(PanelWidth * scale) && p.Height >= (int)((PanelHeight - PictureHeight) * scale)
            && Flat(4, PictureHeight + 4, PanelWidth - 8, 16, Panel) && Flat(8, ButtonTop + 40, PanelWidth - 16, 12, Panel)
            && Flat(Side + 20, ButtonTop + 10, ButtonWidth - 40, 18, Panel) && Edge(Side) && Edge(Side + ButtonWidth)
            && Flat(SecondButton + 50, ButtonTop + 3, ButtonWidth - 60, 26, Light) && Flat(SecondButton + 6, ButtonTop + 10, ButtonWidth - 12, 18, Light);
    }

    private static bool Near(int a, int b)
    {
        var (x, y) = (ScreenPicture.Split(a), ScreenPicture.Split(b));
        return Math.Abs(x.R - y.R) <= 6 && Math.Abs(x.G - y.G) <= 6 && Math.Abs(x.B - y.B) <= 6;
    }

    public static FrameworkElement Buttons()
    {
        var c = new Canvas { Width = PanelWidth, Height = Height, Background = Look.Solid(Panel) };
        void Add(double x, string text, int fill, int line, int letters)
        {
            var b = new Border
            {
                Width = ButtonWidth + 2, Height = ButtonHeight + 2, CornerRadius = new(8), BorderThickness = new(1), Background = Look.Solid(fill), BorderBrush = Look.Solid(line),
                Child = new TextBlock
                {
                    Text = text, FontSize = 15, FontWeight = FontWeights.Medium, Foreground = Look.Solid(letters), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    FontFamily = new FontFamily(new Uri("pack://application:,,,/Blimpstrap;component/Assets/Loading/"), "./#Montserrat"),
                },
            };
            Canvas.SetLeft(b, x - 1);
            Canvas.SetTop(b, ButtonTop - Top - 1);
            c.Children.Add(b);
        }
        Add(Side, Close, Panel, Line, Light);
        Add(SecondButton, Home, Light, Light, Panel);
        return new Viewbox { Stretch = Stretch.Fill, Child = c };
    }
}
