using System.Diagnostics;
using System.IO;
using Mimistrap.Core;

namespace Mimistrap.Tests;

/// <summary>Slow checks against the real downloads. They only run when BLIMP_ONLINE is set, and only use a temporary folder.</summary>
public sealed class OnlineTests : IDisposable
{
    private static bool On => Environment.GetEnvironmentVariable("BLIMP_ONLINE") is { Length: > 0 };
    private readonly string _oldBase = Paths.Base;
    private readonly string _dir = Directory.CreateTempSubdirectory("mimi").FullName;

    public OnlineTests() { Paths.Base = _dir; Paths.EnsureCreated(); }
    public void Dispose() { Paths.Base = _oldBase; Directory.Delete(_dir, true); }

    [Fact]
    public async Task Fleasion_page_and_release_can_be_read()
    {
        if (!On) return;
        var s = await Fleasion.CheckAsync();
        Assert.NotNull(s.Works);
        Assert.True(s.Works == true || s.Notice.Length > 0);
    }

    /// <summary>BLIMP_STANDIN: a harmless program that shows a window and saves before.png and after.png of it.</summary>
    [Fact]
    public async Task Shaders_install_and_draw_over_a_window()
    {
        if (!On) return;
        // BLIMP_SHADERS keeps a finished install between runs, which saves the download
        if (Environment.GetEnvironmentVariable("BLIMP_SHADERS") is { Length: > 0 } kept)
        {
            if (!Directory.Exists(kept)) { await Shaders.InstallAsync(_ => { }); CopyFolder(Shaders.Folder, kept); }
            else CopyFolder(kept, Shaders.Folder);
        }
        else await Shaders.InstallAsync(_ => { });
        Assert.True(Shaders.HasDepth);
        Assert.True(File.Exists(Path.Combine(Shaders.Folder, "reshade-shaders", "Shaders", "BlimpFloor.fx")));
        Assert.True(Shaders.RoShadeMenu);
        if (Environment.GetEnvironmentVariable("BLIMP_PRESET") is { Length: > 0 } preset) Shaders.Preset = preset;
        Assert.True(Shaders.IsInstalled);
        Assert.NotEmpty(Shaders.Presets());
        Assert.Contains(Shaders.Preset, Shaders.Presets());
        if (Environment.GetEnvironmentVariable("BLIMP_STANDIN") is not { Length: > 0 } game) return;

        File.WriteAllText(Path.Combine(Shaders.Folder, "games.ini"), $"[Games]\r\nCount=1\r\n[Game0]\r\nExecutable={Path.GetFileName(game)}\r\nName=Roblox\r\nEnabled=1\r\n");
        var folder = Path.GetDirectoryName(game)!;
        var start = new ProcessStartInfo(game);
        start.ArgumentList.Add(folder);
        using var p = Process.Start(start)!;
        await Task.Delay(3000);
        Shaders.Start(minimized: true);
        await p.WaitForExitAsync();
        Assert.True(Shaders.IsRunning());
        Shaders.Stop();
        await Task.Delay(1000);
        Assert.False(Shaders.IsRunning());
        foreach (var log in Directory.GetFiles(Shaders.Folder, "*.log")) File.Copy(log, Path.Combine(folder, Path.GetFileName(log)), true);
        Assert.NotEqual(File.ReadAllBytes(Path.Combine(folder, "before.png")), File.ReadAllBytes(Path.Combine(folder, "after.png")));
    }

    [Fact]
    public async Task Official_shaders_install_and_uninstall()
    {
        if (!On) return;
        await Shaders.InstallAsync(_ => { }, official: true);
        Assert.Equal((true, "Official"), (Shaders.IsInstalled, Shaders.InstalledVersion));
        Assert.Equal(("Home", "Ctrl+F8"), (Shaders.MenuKey, Shaders.SwitchKey));
        Shaders.SwitchKey = "End";
        Assert.Equal("End", Shaders.SwitchKey);
        Assert.Throws<InvalidOperationException>(() => Shaders.MenuKey = "End");
        Assert.Throws<InvalidOperationException>(Shaders.OpenMenu); // nothing is running
        Shaders.Uninstall();
        Assert.False(Shaders.IsInstalled);
        Assert.NotEmpty(Shaders.Presets()); // those stay
        Assert.Equal([Shaders.PresetFolder], Directory.GetFileSystemEntries(Shaders.Folder));
    }

    private static void CopyFolder(string from, string to)
    {
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, true);
        }
    }
}
