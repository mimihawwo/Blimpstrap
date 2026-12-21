using System.Windows;
using System.Windows.Media;

namespace Mimistrap.Views;

/// <summary>
/// The airship from the logo as a solid body that can turn round. Every part has a place in space (X to the nose, Y down,
/// Z to the viewer) and is drawn from there, so it shows its round front halfway instead of getting thin like a turned picture.
/// Seen from the side it is the same drawing as in tools/make-logo.ps1.
/// </summary>
public sealed class Airship : FrameworkElement
{
    // sizes in the logo's units, measured from the middle of the hull
    private const double Long = 172, Round = 82, Left = -190.5, Right = 172, Top = -93, Bottom = 135;
    private const double Middle = (Left + Right) / 2;
    public const double Ratio = (Bottom - Top) / (Right - Left);

    private readonly DrawingVisual _drawing = new();
    private readonly double _scale;
    private readonly Brush _lines;
    private readonly Pen _skin, _strut, _line, _blade;
    private static readonly Brush Hull = Shaded(), Skin = Brushes.White;

    public Airship(double width, Brush lines)
    {
        _scale = width / (Right - Left);
        (Width, Height, _lines) = (width, width * Ratio, lines);
        _skin = new Pen(Skin, 12) { LineJoin = PenLineJoin.Round };
        _strut = new Pen(Skin, 11);
        _line = new Pen(lines, 9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        _blade = new Pen(lines, 11) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        AddVisualChild(_drawing);
        Pose(1, 0);
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => _drawing;

    private static Brush Shaded()
    {
        var b = Look.Fade(90, 0xFFFFFF, 0xFFFFFF, 0xE6D8EC); // a little shade below, so it looks round
        b.GradientStops[1].Offset = 0.55;
        b.Freeze();
        return b;
    }

    /// <summary>The angle for a direction: 0 = nose to the right, half a turn = to the left, and the nose points at the viewer in between.</summary>
    public static double Angle(double facing)
    {
        double t = Math.Acos(Math.Clamp(facing, -1, 1)) / Math.PI;
        return Math.PI * t * t * (3 - 2 * t);
    }

    /// <summary>Half the width of the hull at an angle. It is never narrower than its round front.</summary>
    public static double HalfWidth(double angle) => Math.Sqrt(Math.Pow(Long * Math.Cos(angle), 2) + Math.Pow(Round * Math.Sin(angle), 2));

    /// <param name="facing">1 = nose to the right, -1 = to the left.</param>
    /// <param name="turns">How often the propeller has turned.</param>
    public void Pose(double facing, double turns)
    {
        double angle = Angle(facing), cos = Math.Cos(angle), sin = Math.Sin(angle);
        Point At(double x, double y, double z) => new((x - Middle) * cos - z * sin, y);
        bool Seen(double x, double z) => x / (Long * Long) * sin + z / (Round * Round) * cos > -1e-9;
        static double Radius(double x) => Round * Math.Sqrt(Math.Max(0, 1 - x * x / (Long * Long)));

        using var dc = _drawing.RenderOpen();
        dc.PushTransform(new MatrixTransform(_scale, 0, 0, _scale, Width / 2, -Top * _scale));

        // the tail is behind the hull, because the nose is what comes round to the front
        double spin = turns * 2 * Math.PI;
        const double tail = -186, blade = 37;
        var tip = new Vector(blade * Math.Sin(spin) * -sin, blade * Math.Cos(spin));
        var hub = At(tail, 0, 0);
        dc.DrawLine(_line, hub, At(-Long + 6, 0, 0));
        dc.DrawLine(_blade, hub + tip, hub - tip);
        dc.DrawEllipse(Skin, null, hub, 8.5, 8.5);
        foreach (int side in new[] { -1, 1 })
            dc.DrawGeometry(Skin, _skin, Shape(true, At(-134, side * 43, 0), At(-170, side * 87, 0), At(-116, side * 87, 0), At(-66, side * 43, 0)));

        foreach (double x in new[] { -24.0, 36 }) dc.DrawLine(_strut, At(x, 60, 0), At(x, 101, 0));
        dc.DrawEllipse(Hull, null, At(0, 0, 0), HalfWidth(angle), Round);

        // the line on each side, from the tail to the first stripe
        foreach (int side in new[] { -1, 1 })
            Trace(dc, Enumerable.Range(0, 13).Select(i => -170 + i * 76 / 12.0).Select(x => (x, 0.0, side * Radius(x))));
        // the stripes: a bow on each side, which closes to a ring while the front comes round
        double reach = Math.PI / 180 * (50 + 40 * Smooth(sin));
        foreach (var (at, bow) in new[] { (-54.0, 15.0), (60.0, 15.0) })
            foreach (int side in new[] { -1, 1 })
                Trace(dc, Enumerable.Range(-12, 25).Select(i =>
                {
                    double a = reach * i / 12, r = Radius(at) - 2;
                    double x = at + bow * (1 - Math.Pow(a / (Math.PI / 180 * 50), 2)) * (1 - Smooth(sin));
                    return (x, r * Math.Sin(a), side * r * Math.Cos(a));
                }));

        // the cabin is a box, so from the front it is as wide as it is deep
        double half = 50 * Math.Abs(cos) + 24 * sin;
        dc.DrawRoundedRectangle(Skin, null, new Rect(At(6, 0, 0).X - half, 97, half * 2, 38), 16, 16);
        int near = cos >= 0 ? 1 : -1;
        if (Math.Abs(cos) > 0.12)
            foreach (double x in new[] { -22.0, 6, 34 }) dc.DrawEllipse(_lines, null, At(x, 116, near * 24), 7 * Math.Abs(cos), 7);
        if (sin > 0.12)
            foreach (double z in new[] { -11.0, 11 }) dc.DrawEllipse(_lines, null, At(56, 116, z), 7 * sin, 7);
        dc.Pop();

        // draws the parts of a line on the hull that are on the near side
        void Trace(DrawingContext to, IEnumerable<(double X, double Y, double Z)> points)
        {
            var run = new List<Point>();
            foreach (var (x, y, z) in points)
                if (Seen(x, z)) run.Add(At(x, y, z)); else Flush();
            Flush();
            void Flush() { if (run.Count > 1) to.DrawGeometry(null, _line, Shape(false, run.ToArray())); run.Clear(); }
        }
    }

    private static double Smooth(double t) => t * t * (3 - 2 * t);

    private static StreamGeometry Shape(bool closed, params Point[] points)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(points[0], closed, closed);
            c.PolyLineTo(points[1..], true, true);
        }
        g.Freeze();
        return g;
    }
}
