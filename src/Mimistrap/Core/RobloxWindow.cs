using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mimistrap.Core;

/// <summary>Sets the title and icon of the Roblox window from outside, and puts the originals back.</summary>
public sealed class RobloxWindow : IDisposable
{
    private readonly System.Diagnostics.Process _process;
    private readonly List<IntPtr> _icons = new();
    private IntPtr _hwnd; // the window that was changed, which is the one to put back
    private string? _originalTitle;
    private (IntPtr Small, IntPtr Big)? _originalIcons;
    private int _generation;

    public RobloxWindow(System.Diagnostics.Process process) => _process = process;

    /// <summary>Zero while Roblox has no window.</summary>
    public IntPtr Handle => Attach() ? _hwnd : IntPtr.Zero;

    private bool Attach()
    {
        if (_hwnd != IntPtr.Zero && IsWindow(_hwnd)) return true;
        try { _process.Refresh(); _hwnd = _process.HasExited ? IntPtr.Zero : _process.MainWindowHandle; } catch { _hwnd = IntPtr.Zero; }
        return _hwnd != IntPtr.Zero;
    }

    /// <summary>
    /// Takes the frame off and fills the screen the window is on. The idea and the extra line of pixels,
    /// without which Windows treats it as real fullscreen, come from Fishstrap (MIT).
    /// </summary>
    public async Task FillScreenAsync(CancellationToken ct)
    {
        for (int i = 0; i < 120 && !(Attach() && IsWindowVisible(_hwnd)); i++) await Task.Delay(500, ct);
        if (!Attach()) return;
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(MonitorFromWindow(_hwnd, 2 /* nearest */), ref info)) return;
        const int style = -16, frame = 0x00C00000 | 0x00040000 | 0x00020000 | 0x00010000 | 0x00080000; // caption, border, buttons, menu
        SetWindowLong(_hwnd, style, GetWindowLong(_hwnd, style) & ~frame);
        var r = info.Screen;
        SetWindowPos(_hwnd, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top + 1, 0x0020 | 0x0040 /* frame changed, show */);
    }

    /// <summary>
    /// Roblox remembers the size of its window, also one that is taller than the space above the taskbar. The bottom of the game,
    /// with its buttons, is then hidden. Such a window is made to fit.
    /// </summary>
    public async Task KeepAboveTaskbarAsync(CancellationToken ct)
    {
        while (true)
        {
            await Task.Delay(1000, ct);
            if (Attach()) Fit(_hwnd);
        }
    }

    public static bool Fit(IntPtr h)
    {
        const int style = -16, caption = 0x00C00000, leftButton = 1;
        if (!IsWindowVisible(h) || IsZoomed(h) || IsIconic(h) || (GetWindowLong(h, style) & caption) != caption || GetAsyncKeyState(leftButton) < 0) return false;
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(MonitorFromWindow(h, 2 /* nearest */), ref info) || !GetWindowRect(h, out var all)
            || DwmGetWindowAttribute(h, 9 /* what is visible of it */, out var seen, Marshal.SizeOf<Rect>()) != 0) return false;
        if (!TooTall((seen.Left, seen.Top, seen.Right, seen.Bottom), (info.Screen.Left, info.Screen.Top, info.Screen.Right, info.Screen.Bottom), info.Work.Bottom - info.Work.Top)) return false;
        // the invisible border around the window stays outside
        int left = Math.Max(seen.Left, info.Work.Left), right = Math.Max(Math.Min(seen.Right, info.Work.Right), left + 200);
        SetWindowPos(h, IntPtr.Zero, left - (seen.Left - all.Left), info.Work.Top - (seen.Top - all.Top),
            right - left + (seen.Left - all.Left) + (all.Right - seen.Right),
            info.Work.Bottom - info.Work.Top + (seen.Top - all.Top) + (all.Bottom - seen.Bottom), 0x0004 | 0x0010 /* keep the order, don't activate */);
        return true;
    }

    /// <summary>True for a window that cannot fit above the taskbar. One that covers the whole screen is fullscreen and meant to.</summary>
    public static bool TooTall((int Left, int Top, int Right, int Bottom) window, (int Left, int Top, int Right, int Bottom) screen, int space) =>
        window.Bottom - window.Top > space
        && !(window.Left <= screen.Left && window.Top <= screen.Top && window.Right >= screen.Right && window.Bottom >= screen.Bottom);

    public void SetTitle(string title)
    {
        if (!Attach()) return;
        if (_originalTitle is null)
        {
            var sb = new StringBuilder(256);
            GetWindowText(_hwnd, sb, sb.Capacity);
            _originalTitle = sb.ToString();
        }
        SetWindowText(_hwnd, title);
    }

    public async Task SetIconAsync(string pngUrl, CancellationToken ct = default)
    {
        var generation = _generation;
        byte[] bytes;
        try { bytes = await Http.Client.GetByteArrayAsync(pngUrl, ct); }
        catch (Exception ex) when (!ct.IsCancellationRequested) { Logger.Write(ex, "Could not load the game icon"); return; }
        if (generation == _generation) SetIcon(bytes); // otherwise the player left while it was loading
    }

    public void SetIcon(byte[] image)
    {
        try
        {
            using var ms = new MemoryStream(image);
            var frame = BitmapDecoder.Create(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
            if (!Attach()) return;
            var small = CreateIcon(frame, 32);
            var big = CreateIcon(frame, 128);
            if (small == IntPtr.Zero || big == IntPtr.Zero) return;
            if (!Send(_hwnd, SetIconMessage, 0, small, out var oldSmall)) return;
            _originalIcons ??= (oldSmall, IntPtr.Zero);
            if (Send(_hwnd, SetIconMessage, 1, big, out var oldBig)) _originalIcons = (_originalIcons.Value.Small, oldBig);
        }
        catch (Exception ex) { Logger.Write(ex, "Could not set the game icon"); }
    }

    public void Restore()
    {
        _generation++;
        var alive = _hwnd != IntPtr.Zero && IsWindow(_hwnd);
        if (alive && _originalTitle is not null) SetWindowText(_hwnd, _originalTitle);
        _originalTitle = null;
        if (alive && _originalIcons is { } o)
        {
            // keep our icons when the window doesn't answer, because it may still be drawing them
            if (!Send(_hwnd, SetIconMessage, 0, o.Small, out _) | !Send(_hwnd, SetIconMessage, 1, o.Big, out _)) return;
        }
        _originalIcons = null;
        foreach (var icon in _icons) DestroyIcon(icon);
        _icons.Clear();
    }
    /// <summary>Asks Roblox to close, the same as its own close button.</summary>
    public void Close()
    {
        try { _process.CloseMainWindow(); } catch (Exception ex) { Logger.Write(ex, "Could not close Roblox"); }
    }

    public void Dispose() => Restore();

    private const int SetIconMessage = 0x0080;

    /// <summary>False when the window hangs or is gone.</summary>
    private static bool Send(IntPtr h, int msg, int size, IntPtr icon, out IntPtr previous) =>
        SendMessageTimeout(h, msg, size, icon, 2 /* abort if hung */, 1000, out previous) != IntPtr.Zero;
    private IntPtr CreateIcon(BitmapSource source, int size)
    {
        var scaled = new TransformedBitmap(source, new ScaleTransform((double)size / source.PixelWidth, (double)size / source.PixelHeight));
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(scaled));
        using var ms = new MemoryStream();
        enc.Save(ms);
        var data = ms.ToArray();
        var icon = CreateIconFromResourceEx(data, data.Length, true, 0x00030000, size, size, 0);
        if (icon != IntPtr.Zero) _icons.Add(icon);
        return icon;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetWindowText(IntPtr h, string text);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, IntPtr l, int flags, int timeout, out IntPtr result);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr CreateIconFromResourceEx(byte[] data, int size, bool icon, int ver, int cx, int cy, int flags);
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int Size; public Rect Screen, Work; public int Flags; }
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong(IntPtr h, int index, int value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, int flags);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr h, int flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out Rect rect);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attribute, out Rect value, int size);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
}
