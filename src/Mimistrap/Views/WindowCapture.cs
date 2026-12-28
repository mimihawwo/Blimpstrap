using System.Runtime.InteropServices;
using Mimistrap.Core;

namespace Mimistrap.Views;

/// <summary>
/// The picture of one window without anything that lies on top of it, from Windows.Graphics.Capture: the same way OBS and Discord record a window.
/// Written by hand, because the Windows SDK projection would make the program much larger. Interface ids and orders are from Windows.Graphics.winmd.
/// Everything stays on the graphics card, only the asked parts are copied back.
/// </summary>
public sealed unsafe class WindowCapture : IDisposable
{
    private readonly IntPtr _window;
    private IntPtr _device, _context, _winDevice, _item, _pool, _session, _held;
    private (int W, int H) _size;
    private int _left, _top;
    private bool _new;

    private WindowCapture(IntPtr window) => _window = window;

    /// <summary>Null when this Windows can't do it. Needs Windows 10 2004, because older ones would record the mouse pointer too.</summary>
    /// <param name="pause">New pictures come no more often than this, where Windows can do that (since 11 24H2).</param>
    public static WindowCapture? Start(IntPtr window, TimeSpan pause)
    {
        var capture = new WindowCapture(window);
        try { capture.Open(pause); return capture; }
        catch (Exception ex)
        {
            capture.Dispose();
            Logger.Write(ex, "The game can't be looked at");
            return null;
        }
    }

    private void Open(TimeSpan pause)
    {
        const int hardware = 1, bgra = 0x20, sdk = 7;
        Check(D3D11CreateDevice(IntPtr.Zero, hardware, IntPtr.Zero, bgra, IntPtr.Zero, 0, sdk, out _device, out _, out _context));
        using (var threads = Ask(_device, "9B7E4E00-342C-4106-A19F-4F2704F689F0"))
            ((delegate* unmanaged<IntPtr, int, int>)Slot(threads, 5))(threads, 1); // Windows fills the pictures from a thread of its own
        using (var dxgi = Ask(_device, "54ec77fa-1377-44e6-8c32-88fd5f44c84c")) Check(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out _winDevice));

        using (var items = Factory("Windows.Graphics.Capture.GraphicsCaptureItem", "3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"))
        {
            var id = new Guid("79c3f95b-31f7-4ec2-a464-632ef5d30760");
            fixed (IntPtr* item = &_item) Check(((delegate* unmanaged<IntPtr, IntPtr, Guid*, IntPtr*, int>)Slot(items, 3))(items, _window, &id, item));
        }
        long size;
        Check(((delegate* unmanaged<IntPtr, long*, int>)Slot(_item, 7))(_item, &size));
        _size = ((int)size, (int)(size >> 32));
        if (_size.W <= 0 || _size.H <= 0) throw new InvalidOperationException("The window has no size");

        using (var pools = Factory("Windows.Graphics.Capture.Direct3D11CaptureFramePool", "589b103f-6bbc-5df5-a991-02e28b3b66d5"))
        using (var device = Ask(_winDevice, "a37624ab-8d5f-4650-9d3e-9eae3d9bc670"))
        {
            const int format = 87 /* 8 bits each of blue, green, red */, buffers = 2;
            fixed (IntPtr* pool = &_pool) Check(((delegate* unmanaged<IntPtr, IntPtr, int, int, long, IntPtr*, int>)Slot(pools, 6))(pools, device, format, buffers, size, pool));
        }
        fixed (IntPtr* session = &_session) Check(((delegate* unmanaged<IntPtr, IntPtr, IntPtr*, int>)Slot(_pool, 10))(_pool, _item, session));
        using (var s = Ask(_session, "2c39ae40-7d2e-5044-804e-8b6799d4cf9e")) Check(((delegate* unmanaged<IntPtr, byte, int>)Slot(s, 7))(s, 0)); // no pointer
        using (var s = TryAsk(_session, "f2cdd966-22ae-5ea1-9596-3a289344c3be")) if (s != IntPtr.Zero) ((delegate* unmanaged<IntPtr, byte, int>)Slot(s, 7))(s, 0); // no yellow border, since Windows 11
        using (var s = TryAsk(_session, "67c0ea62-1f85-5061-925a-239be0ac09cb")) if (s != IntPtr.Zero) ((delegate* unmanaged<IntPtr, long, int>)Slot(s, 7))(s, pause.Ticks);
        Check(((delegate* unmanaged<IntPtr, int>)Slot(_session, 6))(_session));
    }

    /// <summary>
    /// Makes room, so Windows puts in the picture of now. There is only room for two: until they are taken out nothing more is copied,
    /// so between two looks this costs nothing. Call <see cref="Next"/> a moment later.
    /// </summary>
    public void Refresh()
    {
        for (int i = 0; i < 3 && Pull(); i++) { }
    }

    /// <summary>True when there is a picture that was not looked at yet. A window that shows nothing new has none.</summary>
    public bool Next()
    {
        Refresh();
        if (!_new) return false;
        _new = false;
        return true;
    }

    private bool Pull()
    {
        if (_pool == IntPtr.Zero) return false;
        IntPtr frame;
        if (((delegate* unmanaged<IntPtr, IntPtr*, int>)Slot(_pool, 7))(_pool, &frame) < 0 || frame == IntPtr.Zero) return false;
        Close(ref _held);
        (_held, _new) = (frame, true);
        // the picture is of the whole window with its title bar, but the game only fills the inside
        var corner = new Point();
        ClientToScreen(_window, ref corner);
        if (DwmGetWindowAttribute(_window, 9 /* what is visible of it */, out var seen, sizeof(Rect)) == 0) (_left, _top) = (corner.X - seen.Left, corner.Y - seen.Top);
        return true;
    }

    /// <summary>The window is not as large as its pictures anymore. Start again then.</summary>
    public bool WindowChanged()
    {
        if (_held == IntPtr.Zero) return false;
        long size;
        return ((delegate* unmanaged<IntPtr, long*, int>)Slot(_held, 8))(_held, &size) < 0 || ((int)size, (int)(size >> 32)) != _size;
    }

    /// <summary>A part of the picture, from the inner corner of the window.</summary>
    public ScreenPicture? Read(int x, int y, int w, int h) => Copy(w, h, [(x, y, w, h, 0)]);

    /// <summary>Single pixels spread over the inside of the window. Only their rows are copied.</summary>
    public ScreenPicture? Spread(int width, int height, int columns, int rows)
    {
        var parts = Enumerable.Range(0, rows).Select(i => (0, (int)((i + 0.5) * height / rows), width, 1, i)).ToArray();
        if (Copy(width, rows, parts) is not { } all) return null;
        return new(columns, rows, Enumerable.Range(0, columns * rows).Select(i => all[(int)((i % columns + 0.5) * width / columns), i / columns]).ToArray());
    }

    private ScreenPicture? Copy(int width, int height, (int X, int Y, int W, int H, int To)[] parts)
    {
        if (_held == IntPtr.Zero || width <= 0 || height <= 0) return null;
        IntPtr surface = IntPtr.Zero, texture = IntPtr.Zero, ours = IntPtr.Zero;
        try
        {
            Check(((delegate* unmanaged<IntPtr, IntPtr*, int>)Slot(_held, 6))(_held, &surface));
            using (var access = Ask(surface, "A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"))
            {
                var id = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
                Check(((delegate* unmanaged<IntPtr, Guid*, IntPtr*, int>)Slot(access, 3))(access, &id, &texture));
            }
            var about = new Texture { Width = width, Height = height, Levels = 1, Count = 1, Format = 87, Samples = 1, Usage = 3 /* only for reading back */, Access = 0x20000 };
            Check(((delegate* unmanaged<IntPtr, Texture*, IntPtr, IntPtr*, int>)Slot(_device, 5))(_device, &about, IntPtr.Zero, &ours));
            foreach (var p in parts)
            {
                var box = new Box { Left = p.X + _left, Top = p.Y + _top, Right = p.X + _left + p.W, Bottom = p.Y + _top + p.H, Back = 1 };
                if (box.Left < 0 || box.Top < 0 || box.Right > _size.W || box.Bottom > _size.H) return null;
                ((delegate* unmanaged<IntPtr, IntPtr, int, int, int, int, IntPtr, int, Box*, void>)Slot(_context, 46))(_context, ours, 0, 0, p.To, 0, texture, 0, &box);
            }
            Mapped mapped;
            Check(((delegate* unmanaged<IntPtr, IntPtr, int, int, int, Mapped*, int>)Slot(_context, 14))(_context, ours, 0, 1 /* read */, 0, &mapped));
            var pixels = new int[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0, row = y * width; x < width; x++) pixels[row + x] = ((int*)(mapped.Data + y * mapped.Row))[x] & 0xFFFFFF;
            ((delegate* unmanaged<IntPtr, IntPtr, int, void>)Slot(_context, 15))(_context, ours, 0);
            return new(width, height, pixels);
        }
        catch (Exception ex) { Logger.Write(ex, "The picture of the game can't be read"); return null; }
        finally
        {
            foreach (var p in new[] { surface, texture, ours }) if (p != IntPtr.Zero) Marshal.Release(p);
        }
    }

    public void Dispose()
    {
        Close(ref _held);
        Close(ref _session);
        Close(ref _pool);
        foreach (var p in new[] { _item, _winDevice, _context, _device }) if (p != IntPtr.Zero) Marshal.Release(p);
        _item = _winDevice = _context = _device = IntPtr.Zero;
    }

    /// <summary>These hold on to their pictures until they are closed, not only released.</summary>
    private static void Close(ref IntPtr p)
    {
        if (p == IntPtr.Zero) return;
        using (var c = TryAsk(p, "30d5a829-7fa4-4026-83bb-d75bae4ea99e")) if (c != IntPtr.Zero) ((delegate* unmanaged<IntPtr, int>)Slot(c, 6))(c);
        Marshal.Release(p);
        p = IntPtr.Zero;
    }

    // --- COM ---

    private readonly struct Held(IntPtr p) : IDisposable
    {
        public static implicit operator IntPtr(Held h) => h.P;
        private IntPtr P { get; } = p;
        public void Dispose() { if (P != IntPtr.Zero) Marshal.Release(P); }
    }

    private static void* Slot(IntPtr p, int n) => (*(void***)p)[n];
    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    private static Held TryAsk(IntPtr p, string id)
    {
        var guid = new Guid(id);
        return new(Marshal.QueryInterface(p, in guid, out var other) >= 0 ? other : IntPtr.Zero);
    }

    private static Held Ask(IntPtr p, string id)
    {
        var guid = new Guid(id);
        Check(Marshal.QueryInterface(p, in guid, out var other));
        return new(other);
    }

    private static Held Factory(string type, string id)
    {
        Check(WindowsCreateString(type, type.Length, out var name));
        try
        {
            var guid = new Guid(id);
            Check(RoGetActivationFactory(name, ref guid, out var factory));
            return new(factory);
        }
        finally { WindowsDeleteString(name); }
    }

    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct Box { public int Left, Top, Front, Right, Bottom, Back; }
    [StructLayout(LayoutKind.Sequential)] private struct Texture { public int Width, Height, Levels, Count, Format, Samples, Quality, Usage, Bind, Access, Misc; }
    [StructLayout(LayoutKind.Sequential)] private struct Mapped { public IntPtr Data; public int Row, Depth; }
    [DllImport("d3d11.dll")] private static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr software, int flags, IntPtr levels, int count, int sdk, out IntPtr device, out int level, out IntPtr context);
    [DllImport("d3d11.dll")] private static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr device);
    [DllImport("combase.dll")] private static extern int RoGetActivationFactory(IntPtr type, ref Guid id, out IntPtr factory);
    [DllImport("combase.dll", CharSet = CharSet.Unicode)] private static extern int WindowsCreateString(string text, int length, out IntPtr result);
    [DllImport("combase.dll")] private static extern int WindowsDeleteString(IntPtr text);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h, ref Point point);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attribute, out Rect value, int size);
}
