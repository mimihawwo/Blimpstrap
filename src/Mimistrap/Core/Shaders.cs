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

    /// <summary>One known version, because the menu change in Assets/Shaders/Unishade.exe is built from exactly this one.</summary>
    private static readonly ToolRelease Release = new("0.6.4", $"https://github.com/{Repo}/releases/download/v0.6.4/Unishade-Setup-0.6.4.exe",
        "32e13d4d17a65cac67edbc0dab0081cdf3863d5c0e703338b87f98ef015209e3", 0);

    /// <summary>Downloads Unishade, ReShade and the effect packs into the tools folder. Also updates them.</summary>
    /// <param name="official">Unishade as its makers publish it. False = Mimi's version, which opens ReShade's own menu.</param>
    public static async Task InstallAsync(Action<string> status, bool official = false, CancellationToken ct = default)
    {
        if (IsRunning()) throw new InvalidOperationException("Close Roblox and Unishade first.");
        status("Looking for the download...");
        var release = official ? await ToolDownload.LatestAsync(Repo, @"^Unishade-Setup-[\d.]+\.exe$", ct) ?? throw new InvalidOperationException("Unishade's download could not be found.") : Release;
        var setup = Path.Combine(Paths.Tools, "Unishade-Setup.exe");
        await ToolDownload.DownloadAsync(release, setup, p => status($"Downloading... {p:P0}"), ct);

        status("Installing ReShade and its effects. This takes a minute or two...");
        var log = Path.Combine(Paths.Logs, "Shaders-setup.log");
        var start = new ProcessStartInfo(setup) { UseShellExecute = false };
        foreach (var a in new[] { "--silent", "--portable", "--accept-reshade-license", "--dir", Folder, "--components", "reshade,presets,depth", "--log", log })
            start.ArgumentList.Add(a);
        using var p = Process.Start(start) ?? throw new InvalidOperationException("Setup did not start.");
        try { await p.WaitForExitAsync(ct).WaitAsync(TimeSpan.FromMinutes(10), ct); }
        catch { try { p.Kill(true); } catch { } throw; }
        File.Delete(setup);
        // 2 = installed, but one of the optional effect packs could not be downloaded
        if (p.ExitCode is not (0 or 2) || !IsInstalled) throw new InvalidOperationException($"Setup failed. Details are in {log}");
        // the same program with one change: Home can open ReShade's own menu (tools/unishade)
        if (!official) Unpack("Unishade.exe", Exe);
        // floor reflections for guessed depth, because the usual ones turn its bumps into smears
        Unpack("BlimpFloor.fx", Path.Combine(Folder, "reshade-shaders", "Shaders", "BlimpFloor.fx"));
        Write("Blimpstrap", "Version", official ? "Official" : "Mimi");
        Update();
        Configure();
        Logger.Write($"Shaders installed, Unishade {release.Version}, exit {p.ExitCode}");
    }

    /// <summary>Whose version is installed: "Mimi" or "Official".</summary>
    public static string InstalledVersion => Read("Blimpstrap", "Version") == "Official" ? "Official" : "Mimi";

    /// <summary>Removes ReShade, Unishade and the effects. The presets stay for the next time.</summary>
    public static void Uninstall()
    {
        if (LaunchController.RunningClients() > 0) throw new InvalidOperationException("Close Roblox first.");
        Stop();
        if (!Directory.Exists(Folder)) return;
        for (int i = 0; IsRunning() && i < 20; i++) Thread.Sleep(100); // its files are in use until it is really gone
        foreach (var f in Directory.GetFiles(Folder)) File.Delete(f);
        foreach (var d in Directory.GetDirectories(Folder)) if (!Paths.Same(d, PresetFolder)) Directory.Delete(d, true);
        Logger.Write("Shaders removed");
    }

    /// <summary>Keys Unishade accepts here. They work while Roblox is in front.</summary>
    public static readonly string[] Keys = ["Home", "End", "Insert", "Delete", "PageUp", "PageDown", "Pause", "ScrollLock", "F2", "F4", "F6", "F7", "F8", "F9", "F10", "Ctrl+F8", "Ctrl+Home"];
    public static string MenuKey { get => Key("ToggleKey", "Home"); set => SetKey("ToggleKey", value); }
    public static string SwitchKey { get => Key("OverlayToggleKey", "Ctrl+F8"); set => SetKey("OverlayToggleKey", value); }
    private static string Key(string name, string normal) => Read("Input", name) is { Length: > 0 } key ? key : normal;

    private static void SetKey(string name, string key)
    {
        if (key == (name == "ToggleKey" ? SwitchKey : MenuKey)) throw new InvalidOperationException($"{key} already does the other thing. Pick another key.");
        Write("Input", name, key);
        // Unishade gives F7 to comparing. The same key twice would turn one of them off
        if (key == "F7") Write("Input", "CompareKey", "");
    }

    /// <summary>Opens the shader menu over the game, like the key does.</summary>
    public static void OpenMenu() => Press(1);
    /// <summary>Turns the effects of the running game off or on, like the key does.</summary>
    public static void Switch() => Press(2);

    private static void Press(int shortcut)
    {
        var overlay = FindWindow("RobloxShadeHost", null);
        GetWindowThreadProcessId(overlay, out var pid);
        var running = Running();
        bool ours = running.Any(p => p.Id == pid);
        foreach (var p in running) p.Dispose();
        if (overlay == 0 || !ours) throw new InvalidOperationException("The shaders aren't running. Start Roblox first.");
        if (LaunchController.RunningClients() == 0) throw new InvalidOperationException("Start Roblox first. The shaders are drawn over its window.");
        AllowSetForegroundWindow(pid); // the menu wants to come to the front
        PostMessage(overlay, 0x0312 /* WM_HOTKEY */, shortcut, 0);
    }

    /// <summary>Goes up with every change to Assets/Shaders/Unishade.exe or the presets.</summary>
    private const string Build = "2";
    /// <summary>The presets of build 1 that build 2 replaces, as long as the user didn't change them.</summary>
    private static readonly Dictionary<string, string> OldPresets = new()
    {
        ["RoShade Glossy.ini"] = "9d6ef2b9313f8e87c69ee9c2041b7c51288a1477906f384375a88f99a0ec780b",
        ["RoShade Very Glossy.ini"] = "4fad16dd94b7caf28613bca192ff1250911f71eb0379f24e53b62fd2f71bff12",
    };

    /// <summary>Brings an installation made by an older Blimpstrap up to date. Only while Unishade is closed.</summary>
    private static void Update()
    {
        if (Read("Blimpstrap", "Build") == Build) return;
        try
        {
            foreach (var (name, hash) in OldPresets)
                if (Path.Combine(PresetFolder, name) is var file && File.Exists(file) && Hash(File.ReadAllBytes(file)) == hash) Unpack(name, file);
            if (InstalledVersion == "Mimi") Unpack("Unishade.exe", Exe);
            Write("Menu", "Quiet", "1"); // no icon next to the clock and no window of its own. The official version ignores it
            Write("Menu", "ShowDebugInfo", "0"); // the numbers in the corner of the game
            Write("Blimpstrap", "Build", Build);
        }
        catch (Exception ex) { Logger.Write(ex, "The shaders could not be updated"); } // the older ones still work
    }

    private static string Hash(byte[] data) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(data));

    /// <summary>
    /// The game and the shaders share one graphics card, so what the shaders don't use makes the game smoother.
    /// Best: everything at full size. Balanced: depth from a smaller picture. Fast: also smaller effects, for every second picture on a fast screen.
    /// </summary>
    public static string Speed
    {
        get => Read("Blimpstrap", "Speed") is var speed && speed is ("Best" or "Fast") ? speed : "Balanced";
        set
        {
            var (limit, size, depth) = SpeedValues(value, ScreenRate());
            Write("Performance.Roblox", "FrameRateLimit", limit.ToString());
            Write("Performance.Roblox", "EffectResolution", size.ToString());
            Write("Performance.Roblox", "DepthSize", depth.ToString());
            Write("Blimpstrap", "Speed", value);
        }
    }

    public static (int Limit, int Size, int Depth) SpeedValues(string speed, int screenRate) => speed switch
    {
        "Best" => (0, 100, 518),
        "Fast" => (screenRate >= 120 ? screenRate / 2 : 60, 75, 266),
        _ => (0, 100, 392),
    };

    private static int ScreenRate()
    {
        var screen = GetDC(0);
        try { return GetDeviceCaps(screen, 116 /* VREFRESH */); }
        finally { ReleaseDC(0, screen); }
    }

    /// <summary>Only fills in what is missing, so choices made in the shader menu stay.</summary>
    private static void Configure()
    {
        var games = Path.Combine(Folder, "games.ini");
        if (!File.Exists(games)) File.WriteAllText(games, "[Games]\r\nCount=1\r\n[Game0]\r\nExecutable=RobloxPlayerBeta.exe\r\nName=Roblox\r\nEnabled=1\r\n");
        if (Read("Menu", "DiscordPresence").Length == 0) Write("Menu", "DiscordPresence", "0"); // the launcher has its own
        Write("Menu", "CheckForUpdates", "0"); // the launcher updates it
        AddRoShadePresets();
        if (Read("Menu", "ReShadeMenu").Length == 0) RoShadeMenu = true;
        if (Preset.Length == 0) Preset = Presets().FirstOrDefault(p => p == "RoShade High.ini") ?? Presets().FirstOrDefault() ?? "";
        if (Read("Blimpstrap", "Speed").Length == 0) Speed = "Balanced";
        PrepareReShade();
    }

    private static void AddRoShadePresets()
    {
        Directory.CreateDirectory(PresetFolder);
        foreach (var name in RoShadePresets)
        {
            var target = Path.Combine(PresetFolder, name);
            if (File.Exists(target)) continue; // may hold the user's changes
            Unpack(name, target);
        }
    }

    private static void Unpack(string name, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        using var from = typeof(Shaders).Assembly.GetManifestResourceStream("Shaders/" + name)!;
        using var to = File.Create(target);
        from.CopyTo(to);
    }

    public static IEnumerable<string> RoShadePresets => typeof(Shaders).Assembly.GetManifestResourceNames()
        .Where(n => n.StartsWith("Shaders/") && n.EndsWith(".ini")).Select(n => n["Shaders/".Length..]);

    public static bool HasDepth => File.Exists(Path.Combine(Folder, "depth-anything-v2-small.onnx"));

    /// <summary>True: Home opens ReShade's own menu in RoShade's dark blue. False: it opens Unishade's menu.</summary>
    public static bool RoShadeMenu
    {
        get => Read("Menu", "ReShadeMenu") == "1";
        set
        {
            Write("Menu", "ReShadeMenu", value ? "1" : "0");
            var file = Path.Combine(Folder, "ReShade.ini");
            if (value && File.Exists(file)) File.WriteAllText(file, WithRoShadeStyle(File.ReadAllText(file)));
        }
    }

    /// <summary>Colours measured from a RoShade screenshot: grey-black panels, dark blue buttons, no rounded corners.</summary>
    public static string WithRoShadeStyle(string ini)
    {
        var lines = ini.Split("\r\n").ToList();
        int at = lines.IndexOf("[STYLE]");
        if (at >= 0)
        {
            int end = lines.FindIndex(at + 1, l => l.StartsWith('['));
            lines.RemoveRange(at, (end < 0 ? lines.Count : end) - at);
        }
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        static string Color(int rgb, double alpha = 1) => string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{(rgb >> 16) / 255.0:0.000000},{(rgb >> 8 & 255) / 255.0:0.000000},{(rgb & 255) / 255.0:0.000000},{alpha:0.000000}");
        const int text = 0xE6E4E4, panel = 0x211F1F, field = 0x2B2829, fieldHover = 0x383536, line = 0x5B5657,
            blue = 0x264383, blueHover = 0x3059B8, bright = 0x2E64D2, grab = 0x2B3F6C;
        lines.AddRange(["", "[STYLE]", "StyleIndex=4", "EditorStyleIndex=0", @"Font=C:\Windows\Fonts\seguisb.ttf", "FontSize=14"]);
        foreach (var (names, rgb, alpha) in new[]
        {
            ("Text", text, 1.0), ("TextDisabled", 0x8A8788, 1), ("WindowBg PopupBg DockingEmptyBg", panel, 1), ("ChildBg BorderShadow", 0, 0),
            ("Border Separator", line, 1), ("FrameBg ScrollbarBg", field, 1), ("FrameBgHovered FrameBgActive", fieldHover, 1),
            ("TitleBg TitleBgActive TitleBgCollapsed MenuBarBg", 0x254485, 1), ("CheckMark TextLink NavCursor", bright, 1),
            ("ScrollbarGrab SliderGrab", grab, 1), ("ScrollbarGrabHovered ScrollbarGrabActive SliderGrabActive", blueHover, 1),
            ("Button Header", blue, 1), ("ButtonHovered HeaderHovered", blueHover, 1), ("ButtonActive HeaderActive", bright, 1),
            ("SeparatorHovered SeparatorActive ResizeGripHovered ResizeGripActive TabSelectedOverline", bright, 1), ("ResizeGrip", blue, 1),
            ("Tab TabDimmed", 0x2D59C0, 1), ("TabHovered TabSelected TabDimmedSelected", bright, 1), ("DockingPreview TextSelectedBg", bright, 0.5), ("ModalWindowDimBg", 0, 0.6),
        })
            foreach (var name in names.Split(' ')) lines.Add($"{name}={Color(rgb, alpha)}");
        foreach (var part in new[] { "Window", "Child", "Frame", "Popup", "Scrollbar", "Grab", "Tab" }) lines.Add(part + "Rounding=0.000000");
        lines.Add("");
        return string.Join("\r\n", lines);
    }

    /// <summary>Compiling every effect takes over a minute. ReShade can load only the ones in use, but only when it knows
    /// the preset from the start, and Unishade tells it later. Its menu keeps a button that loads the rest.</summary>
    private static void PrepareReShade()
    {
        var file = Path.Combine(Folder, "ReShade.ini");
        if (!File.Exists(file)) return;
        try
        {
            var old = File.ReadAllText(file);
            var ini = OnlyUsedEffects(old, File.Exists(Path.Combine(PresetFolder, Preset)) ? Preset : "");
            if (ini != old) File.WriteAllText(file, ini);
        }
        catch (Exception ex) { Logger.Write(ex, "ReShade settings could not be changed"); } // it works without, only slower
    }

    public static string OnlyUsedEffects(string ini, string preset)
    {
        var lines = ini.Split("\r\n").ToList();
        int general = lines.IndexOf("[GENERAL]");
        if (general < 0) { lines.Insert(0, "[GENERAL]"); general = 0; }
        int end = lines.FindIndex(general + 1, l => l.StartsWith('['));
        if (end < 0) end = lines.Count;
        int Find(string key) => lines.FindIndex(general, end - general, l => l.StartsWith(key + "="));

        if (Find("SkipLoadingDisabledEffects") < 0) { lines.Insert(general + 1, "SkipLoadingDisabledEffects=1"); end++; }
        if (preset.Length > 0)
        {
            var path = @"PresetPath=.\presets\" + preset;
            if (Find("PresetPath") is >= 0 and var at) lines[at] = path; else lines.Insert(general + 1, path);
        }
        return string.Join("\r\n", lines);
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
        if (!IsRunning())
        {
            Update();
            if (Read("Blimpstrap", "Speed").Length == 0) Speed = "Balanced";
            PrepareReShade();
        }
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

    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("gdi32.dll")] private static extern int GetDeviceCaps(nint dc, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindow(string type, string? title);
    [DllImport("user32.dll")] private static extern bool PostMessage(nint h, uint msg, nint w, nint l);
    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int pid);
    private delegate bool EnumProc(nint hwnd, nint param);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, nint param);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out int pid);
    [DllImport("user32.dll")] private static extern nint SendMessageTimeout(nint h, uint msg, nint w, nint l, uint flags, uint ms, out nint result);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetPrivateProfileString(string section, string key, string fallback, StringBuilder value, int size, string file);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool WritePrivateProfileString(string section, string key, string value, string file);
}
