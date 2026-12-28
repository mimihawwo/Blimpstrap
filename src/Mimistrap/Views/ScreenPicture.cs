using System.Runtime.InteropServices;

namespace Mimistrap.Views;

/// <summary>A few pixels of the game, as 0xRRGGBB.</summary>
public sealed record ScreenPicture(int Width, int Height, int[] Pixels)
{
    public int this[int x, int y] => Pixels[y * Width + x];

    /// <summary>Copies a part of the screen, with everything that lies on it. See <see cref="WindowCapture"/> for the game alone.</summary>
    public static ScreenPicture? Take(int x, int y, int w, int h)
    {
        if (w <= 0 || h <= 0) return null;
        IntPtr screen = GetDC(IntPtr.Zero), memory = CreateCompatibleDC(screen), bitmap = IntPtr.Zero, before = IntPtr.Zero;
        try
        {
            var info = new BitmapInfo { Size = 40, Width = w, Height = -h, Planes = 1, Bits = 32 };
            bitmap = CreateDIBSection(memory, ref info, 0, out var bits, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero) return null;
            before = SelectObject(memory, bitmap);
            const int copy = 0x00CC0020;
            if (!BitBlt(memory, 0, 0, w, h, screen, x, y, copy)) return null;
            GdiFlush();
            var pixels = new int[w * h];
            Marshal.Copy(bits, pixels, 0, pixels.Length);
            for (int i = 0; i < pixels.Length; i++) pixels[i] &= 0xFFFFFF;
            return new(w, h, pixels);
        }
        finally
        {
            if (before != IntPtr.Zero) SelectObject(memory, before);
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            DeleteDC(memory);
            ReleaseDC(IntPtr.Zero, screen);
        }
    }

    public static (int R, int G, int B) Split(int c) => (c >> 16 & 255, c >> 8 & 255, c & 255);

    [StructLayout(LayoutKind.Sequential)] private struct BitmapInfo
    {
        public int Size, Width, Height; public short Planes, Bits;
        public int Compression, ImageSize, XPerMeter, YPerMeter, Used, Important, Colour;
    }
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, int usage, out IntPtr bits, IntPtr section, int offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] private static extern bool GdiFlush();
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int operation);
}

/// <summary>
/// Knows when Roblox's own loading screen is really gone. The log only says when the server's data begins to arrive. The screen stays
/// until the character is there, and nothing is written then. So after that line the game's window is looked at.
/// </summary>
public sealed class LoadingEnd
{
    /// <summary>The screen can still be fading in before the first look.</summary>
    public static readonly TimeSpan FirstLook = TimeSpan.FromSeconds(0.9), Longest = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(0.07);
    public const int Columns = 48, Rows = 27;

    private DateTime? _arrived;
    private DateTime _next;
    private int _gone;

    public bool Began => _arrived is not null;

    /// <summary>The log says that the game's data arrives. Only the first time counts, so nothing can make it wait for longer.</summary>
    public void Arrived(DateTime now)
    {
        if (_arrived is not null) return;
        _arrived = now;
        _next = now + FirstLook;
    }

    /// <param name="look">True while the loading screen is there, null when that can't be seen right now.</param>
    public bool IsOver(DateTime now, Func<bool?> look)
    {
        if (_arrived is not { } since) return false;
        if (now - since >= Longest) return true;
        if (now < _next) return false;
        _next = now + Pause;
        if (look() is not { } there) return false;
        _gone = there ? 0 : _gone + 1;
        return _gone >= 2; // one odd picture is not the end
    }

    /// <summary>
    /// One flat colour, almost black: Roblox's loading screen is around rgb(8,8,8) to rgb(9,9,11), and shaders such as ReShade can nudge it
    /// slightly brighter, darker, or tinted. Only the middle (picture, name), the button in the corner and the lowest part (text, moving line)
    /// have something on them. Pure black and near-black fade-to-black (rgb &lt;= 3) are not it: games use those while fading.
    /// </summary>
    public static bool IsLoadingScreen(ScreenPicture p) => Check(p).Loading;

    public static (bool Loading, string Info) Check(ScreenPicture p)
    {
        var rs = new List<int>(p.Width * p.Height);
        var gs = new List<int>(p.Width * p.Height);
        var bs = new List<int>(p.Width * p.Height);
        for (int y = 0; y < p.Height; y++)
            for (int x = 0; x < p.Width; x++)
            {
                double fx = (x + 0.5) / p.Width, fy = (y + 0.5) / p.Height;
                if (fy > 0.9 || fx is > 0.3 and < 0.7 && fy > 0.2 || fx < 0.12 && fy < 0.2) continue;
                var (r, g, b) = ScreenPicture.Split(p[x, y]);
                rs.Add(r); gs.Add(g); bs.Add(b);
            }
        int all = rs.Count;
        if (all == 0) return (false, "empty");
        var sr = rs.Order().ToArray(); var sg = gs.Order().ToArray(); var sb = bs.Order().ToArray();
        int mr = sr[all / 2], mg = sg[all / 2], mb = sb[all / 2];
        int flat = 0;
        for (int i = 0; i < all; i++)
            if (Math.Abs(rs[i] - mr) <= 5 && Math.Abs(gs[i] - mg) <= 5 && Math.Abs(bs[i] - mb) <= 5) flat++;
        int max = Math.Max(mr, Math.Max(mg, mb)), min = Math.Min(mr, Math.Min(mg, mb));
        bool loading = max >= 4 && max <= 22 && max - min <= 8 && flat >= all * 0.97;
        return (loading, $"median=({mr},{mg},{mb}) flat={flat}/{all}");
    }
}
