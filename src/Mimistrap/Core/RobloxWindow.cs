using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mimistrap.Core;

/// <summary>Sets the title and icon of the Roblox window from outside, and puts the originals back.</summary>
public sealed class RobloxWindow : IDisposable
{
    private readonly System.Diagnostics.Process _process;
    private string? _originalTitle;
    private readonly List<IntPtr> _icons = new();
    private bool _iconChanged;

    public RobloxWindow(System.Diagnostics.Process process) => _process = process;

    private IntPtr Handle
    {
        get { try { _process.Refresh(); return _process.HasExited ? IntPtr.Zero : _process.MainWindowHandle; } catch { return IntPtr.Zero; } }
    }

    public void SetTitle(string title)
    {
        var h = Handle;
        if (h == IntPtr.Zero) return;
        if (_originalTitle is null)
        {
            var sb = new StringBuilder(256);
            GetWindowText(h, sb, sb.Capacity);
            _originalTitle = sb.ToString();
        }
        SetWindowText(h, title);
    }

    public async Task SetIconAsync(string pngUrl)
    {
        try
        {
            var bytes = await Http.Client.GetByteArrayAsync(pngUrl);
            using var ms = new MemoryStream(bytes);
            var frame = BitmapDecoder.Create(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
            var h = Handle;
            if (h == IntPtr.Zero) return;
            // one icon for the caption, one for the taskbar
            Send(h, 0, CreateIcon(frame, 32));
            Send(h, 1, CreateIcon(frame, 128));
            _iconChanged = true;
        }
        catch (Exception ex) { Logger.Write(ex, "Could not set the game icon"); }
    }

    public void Restore()
    {
        var h = Handle;
        if (h != IntPtr.Zero)
        {
            if (_originalTitle is not null) SetWindowText(h, _originalTitle);
            if (_iconChanged) { Send(h, 0, IntPtr.Zero); Send(h, 1, IntPtr.Zero); } // falls back to the class icon
        }
        _originalTitle = null;
        _iconChanged = false;
        foreach (var icon in _icons) DestroyIcon(icon);
        _icons.Clear();
    }

    /// <summary>Asks Roblox to close, the same as its own close button.</summary>
    public void Close()
    {
        try { _process.CloseMainWindow(); } catch (Exception ex) { Logger.Write(ex, "Could not close Roblox"); }
    }

    public void Dispose() => Restore();

    private static void Send(IntPtr h, int size, IntPtr icon) =>
        SendMessageTimeout(h, 0x0080 /* WM_SETICON */, size, icon, 2 /* abort if hung */, 1000, out _);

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
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
}
