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
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
}
