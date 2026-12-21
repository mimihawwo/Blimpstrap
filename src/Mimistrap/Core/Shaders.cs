using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Mimistrap.Core;

/// <summary>
/// Real ReShade effects through Unishade (MIT, github.com/OMouta/Unishade). It copies the Roblox window with the normal
/// Windows capture feature and draws it again on top, so nothing is loaded into Roblox itself.
/// </summary>
public static class Shaders
{
    public const string Repo = "OMouta/Unishade";
    public static string Folder => Path.Combine(Paths.Tools, "Shaders");
    private static string Exe => Path.Combine(Folder, "Unishade.exe");
    private static string Ini => Path.Combine(Folder, "RobloxShadeHost.ini"); // Unishade kept its old file name
    public static string PresetFolder => Path.Combine(Folder, "presets");
    public static bool IsInstalled => File.Exists(Exe) && File.Exists(Path.Combine(Folder, "dxgi.dll"));

    /// <summary>Downloads Unishade, ReShade and the effect packs into the tools folder. Also updates them.</summary>
    public static async Task InstallAsync(Action<string> status, CancellationToken ct = default)
    {
        if (IsRunning()) throw new InvalidOperationException("Close Roblox and Unishade first.");
        status("Looking for the newest version...");
        var release = await ToolDownload.LatestAsync(Repo, @"^Unishade-Setup-[\d.]+\.exe$", ct)
                      ?? throw new InvalidOperationException("No download was found on Unishade's GitHub page.");
        var setup = Path.Combine(Paths.Tools, "Unishade-Setup.exe");
        await ToolDownload.DownloadAsync(release, setup, p => status($"Downloading... {p:P0}"), ct);

        status("Installing ReShade and its effects. This takes about a minute...");
        var log = Path.Combine(Paths.Logs, "Shaders-setup.log");
        var start = new ProcessStartInfo(setup) { UseShellExecute = false };
        foreach (var a in new[] { "--silent", "--portable", "--accept-reshade-license", "--dir", Folder, "--components", "reshade,presets", "--log", log })
            start.ArgumentList.Add(a);
        using var p = Process.Start(start) ?? throw new InvalidOperationException("Setup did not start.");
        try { await p.WaitForExitAsync(ct).WaitAsync(TimeSpan.FromMinutes(10), ct); }
        catch { try { p.Kill(true); } catch { } throw; }
        File.Delete(setup);
        // 2 = installed, but one of the optional effect packs could not be downloaded
        if (p.ExitCode is not (0 or 2) || !IsInstalled) throw new InvalidOperationException($"Setup failed. Details are in {log}");
        Configure();
        Logger.Write($"Shaders installed, Unishade {release.Version}, exit {p.ExitCode}");
    }

    /// <summary>Only fills in what is missing, so choices made in the shader menu stay.</summary>
    private static void Configure()
    {
        var games = Path.Combine(Folder, "games.ini");
        if (!File.Exists(games)) File.WriteAllText(games, "[Games]\r\nCount=1\r\n[Game0]\r\nExecutable=RobloxPlayerBeta.exe\r\nName=Roblox\r\nEnabled=1\r\n");
        if (Read("Menu", "DiscordPresence").Length == 0) Write("Menu", "DiscordPresence", "0"); // the launcher has its own
        if (Preset.Length == 0 && Presets().FirstOrDefault() is { } first) Preset = first;
    }

    public static List<string> Presets() => Directory.Exists(PresetFolder)
        ? Directory.GetFiles(PresetFolder, "*.ini", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(PresetFolder, f)).Order(StringComparer.OrdinalIgnoreCase).ToList()
        : new();

    /// <summary>The ReShade preset used for Roblox, relative to the presets folder.</summary>
    public static string Preset { get => Read("GamePresets", "Roblox"); set => Write("GamePresets", "Roblox", value); }

    public static string AddPreset(string file)
    {
        if (!File.ReadLines(file).Take(400).Any(l => l.TrimStart().StartsWith("Techniques", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("That file is not a ReShade preset.");
        Directory.CreateDirectory(PresetFolder);
        var name = Path.GetFileName(file);
        var target = Path.Combine(PresetFolder, name);
        for (int i = 2; File.Exists(target); i++) target = Path.Combine(PresetFolder, name = $"{Path.GetFileNameWithoutExtension(file)} {i}.ini");
        File.Copy(file, target);
        return name;
    }

    private static List<Process> Running()
    {
        var mine = new List<Process>();
        foreach (var p in Process.GetProcessesByName("Unishade"))
        {
            string? path = null;
            try { path = p.MainModule?.FileName; } catch { }
            if (string.Equals(path, Exe, StringComparison.OrdinalIgnoreCase)) mine.Add(p); else p.Dispose();
        }
        return mine;
    }

    public static bool IsRunning() => Running().Count > 0;

    public static void Start(bool minimized)
    {
        if (!IsInstalled) return;
        if (minimized && IsRunning()) return;
        Process.Start(new ProcessStartInfo(Exe, minimized ? "--minimized" : "") { UseShellExecute = false, WorkingDirectory = Folder })?.Dispose();
        Logger.Write("Shaders started");
    }

    /// <summary>Lets Unishade save its presets the way it does when Windows shuts down, then ends it.</summary>
    public static void Stop()
    {
        foreach (var p in Running())
            using (p)
                try
                {
                    EnumWindows((h, _) =>
                    {
                        GetWindowThreadProcessId(h, out var pid);
                        if (pid == p.Id) SendMessageTimeout(h, 0x0016 /* WM_ENDSESSION */, 1, 0, 2, 2000, out _);
                        return true;
                    }, 0);
                    p.Kill();
                }
                catch (Exception ex) { Logger.Write(ex, "Shaders could not be closed"); }
    }

    private static string Read(string section, string key)
    {
        var sb = new StringBuilder(1024);
        GetPrivateProfileString(section, key, "", sb, sb.Capacity, Ini);
        return sb.ToString();
    }

    private static void Write(string section, string key, string value)
    {
        if (!Directory.Exists(Folder)) return;
        if (!File.Exists(Ini)) File.WriteAllText(Ini, "", Encoding.Unicode); // otherwise Windows writes it without Unicode names
        if (!WritePrivateProfileString(section, key, value, Ini)) throw new IOException("The shader settings could not be saved.");
    }

    private delegate bool EnumProc(nint hwnd, nint param);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, nint param);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out int pid);
    [DllImport("user32.dll")] private static extern nint SendMessageTimeout(nint h, uint msg, nint w, nint l, uint flags, uint ms, out nint result);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetPrivateProfileString(string section, string key, string fallback, StringBuilder value, int size, string file);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool WritePrivateProfileString(string section, string key, string value, string file);
}
