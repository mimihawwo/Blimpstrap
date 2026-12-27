using System.Runtime.InteropServices;

namespace Mimistrap.Views;

/// <summary>A few pixels of the screen, as 0xRRGGBB. Our own windows are not in it once <see cref="OverlayWindow.KeepOutOfPictures"/> was called.</summary>
public sealed record ScreenPicture(int Width, int Height, int[] Pixels)
{
    public int this[int x, int y] => Pixels[y * Width + x];

    /// <summary>Copies a part of the screen. A smaller <paramref name="toWidth"/> and <paramref name="toHeight"/> take single pixels spread over it.</summary>
    public static ScreenPicture? Take(int x, int y, int w, int h, int toWidth = 0, int toHeight = 0)
    {
        if (toWidth <= 0) (toWidth, toHeight) = (w, h);
        if (w <= 0 || h <= 0 || toHeight <= 0) return null;
        IntPtr screen = GetDC(IntPtr.Zero), memory = CreateCompatibleDC(screen), bitmap = IntPtr.Zero, before = IntPtr.Zero;
        try
        {
            var info = new BitmapInfo { Size = 40, Width = toWidth, Height = -toHeight, Planes = 1, Bits = 32 };
            bitmap = CreateDIBSection(memory, ref info, 0, out var bits, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero) return null;
            before = SelectObject(memory, bitmap);
            const int copy = 0x00CC0020, singlePixels = 3;
            SetStretchBltMode(memory, singlePixels);
            if (!StretchBlt(memory, 0, 0, toWidth, toHeight, screen, x, y, w, h, copy)) return null;
            GdiFlush();
            var pixels = new int[toWidth * toHeight];
            Marshal.Copy(bits, pixels, 0, pixels.Length);
            for (int i = 0; i < pixels.Length; i++) pixels[i] &= 0xFFFFFF;
            return new(toWidth, toHeight, pixels);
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
    [DllImport("gdi32.dll")] private static extern int SetStretchBltMode(IntPtr dc, int mode);
    [DllImport("gdi32.dll")] private static extern bool StretchBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int fw, int fh, int operation);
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
    private const int Columns = 48, Rows = 27;

    private DateTime? _arrived;
    private DateTime _next;
    private int _gone;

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

    public static bool? Look(int x, int y, int w, int h) => ScreenPicture.Take(x, y, w, h, Columns, Rows) is { } p ? IsLoadingScreen(p) : null;

    /// <summary>
    /// One flat colour, almost black, rgb(8,8,8). Only the middle (picture, name), the button in the corner and the lowest part (text, moving line)
    /// have something on them. Pure black is not it: that is what many games show while they fade in.
    /// </summary>
    public static bool IsLoadingScreen(ScreenPicture p)
    {
        int all = 0, flat = 0;
        for (int y = 0; y < p.Height; y++)
            for (int x = 0; x < p.Width; x++)
            {
                double fx = (x + 0.5) / p.Width, fy = (y + 0.5) / p.Height;
                if (fy > 0.9 || fx is > 0.3 and < 0.7 && fy > 0.2 || fx < 0.12 && fy < 0.2) continue;
                all++;
                var (r, g, b) = ScreenPicture.Split(p[x, y]);
                if (Math.Min(r, Math.Min(g, b)) >= 4 && Math.Max(r, Math.Max(g, b)) <= 14 && Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) <= 4) flat++;
            }
        return flat >= all * 0.97; // the mouse pointer may be on it
    }
}
