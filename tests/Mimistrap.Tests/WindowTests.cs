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
            w.SetTitle("Roblox - Example");
            Assert.Equal("Roblox - Example", Title(p));
            w.Dispose();
            Assert.Equal("Roblox", Title(p));
            w.Close();
            Assert.True(p.WaitForExit(5000));
        }
        finally { if (!p.HasExited) p.Kill(); }
    }

    private static string Title(Process p) { p.Refresh(); return p.MainWindowTitle; }
}
