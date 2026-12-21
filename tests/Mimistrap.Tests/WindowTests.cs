using System.Diagnostics;
using System.Windows;
using Mimistrap.Core;

namespace Mimistrap.Tests;

public class WindowTests
{
    /// <summary>Uses a throwaway PowerShell window in place of Roblox.</summary>
    [Fact]
    public async Task Title_is_set_and_put_back()
    {
        var script = "Add-Type -A PresentationFramework; $w=New-Object Windows.Window; $w.Title='Roblox'; $w.Width=200; $w.Height=100; $w.ShowActivated=$false; $w.ShowDialog()";
        using var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -STA -Command \"{script}\"") { CreateNoWindow = true, UseShellExecute = false })!;
        try
        {
            for (int i = 0; i < 60 && Title(p) != "Roblox"; i++) await Task.Delay(250);
            Assert.Equal("Roblox", Title(p));
            var w = new RobloxWindow(p);
            var icons = (Icon(p, 0), Icon(p, 1));
            w.SetTitle("Roblox - Example");
            w.SetIcon(System.IO.File.ReadAllBytes(System.IO.Path.Combine(AppContext.BaseDirectory, "logo.png")));
            Assert.NotEqual(icons, (Icon(p, 0), Icon(p, 1)));
            Assert.Equal("Roblox - Example", Title(p));
            w.Dispose();
            Assert.Equal("Roblox", Title(p));
            Assert.Equal(icons, (Icon(p, 0), Icon(p, 1)));
            w.Close();
            Assert.True(p.WaitForExit(5000));
        }
        finally { if (!p.HasExited) p.Kill(); }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    private static IntPtr Icon(Process p, int size) { p.Refresh(); return SendMessage(p.MainWindowHandle, 0x7F, size, 0); }
    private static string Title(Process p) { p.Refresh(); return p.MainWindowTitle; }
}
