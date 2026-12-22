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
        UnpackEffects();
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
    private const string Build = "5";
    /// <summary>Presets of older builds that were replaced, as long as the user didn't change them. The hashes leave out line endings.</summary>
    private static readonly Dictionary<string, string[]> OldPresets = new()
    {
        ["RoShade Low.ini"] = ["1a1f0bac3df7cf3030a046aba6ebb5a569dab21f874fe4c5df72011499d0bc29"],
        ["RoShade Medium.ini"] = ["9bdba8f7f85f743ccbb16ed04bb7ef66e82c29e0cccc28515a061a88cae1bad8"],
        ["RoShade High.ini"] = ["1fdcc04c368ac582165a6a09daab6348d37476d85407a46071cea6481853a125", "d01d754afcd5bff0239942a1ce16587f32c9d43867531928b725006ebf515bb4"],
        ["RoShade Glossy.ini"] = ["b591e9db101ccd8be83ea87af6034f8ca9b332990bc725bd0087860b35f5203a", "a57a889f831b1a118e1b661e5e431d4b77e0a89587a60c60fdce4140e14a08b9", "55aee549f9ed81e7be9a1f0e17ef8f9d401b3cb439f854edaaa4af0bcf2d6cc9"],
        ["RoShade Very Glossy.ini"] = ["f1c5a51fd4c0b76fd8a3bfb3c08c445f5deb12e7b3a89a147e71d000128741aa", "350f122bf6e1002527912845143c5e0552e8877c127a999facb93cb1d98a119c", "6e32d857fe66c4d50e7e0e48f18f3a0c98924fcd315b2f2315d0adf4f51f9f6d"],
        ["RoShade Reflections (depth).ini"] = ["f68f8154acd647679787f2879f03e8241aca5004437f38df8fd2a7c52a9138a7", "249cc91b8ad521d729bba51ffb3da84569415cd05d711e0e7abf2209d6dd0825"],
        ["RoShade Cinematic (depth).ini"] = ["63051be692865e28726ebf004402ba95d013319b8f03be72fbf0ccbb7e79e596", "22e11643d37607173eace1f01d35276358a942d549a02fb5914c7af51e5affcf", "845c3e5b4b482cb2123d05fdc27fd7d6dc0abc5e38c3b812715a2c0468403ee7"],
        ["RoShade Snow.ini"] = ["aaf2d0c5eb5517be4d408573d647279310d130b40de4891d3cd396c93b4b229b"],
    };

    public static bool IsOldPreset(string name, byte[] data) => OldPresets.TryGetValue(name, out var hashes)
        && hashes.Contains(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(data.Where(b => b != '\r').ToArray())));

    /// <summary>Our own effects: reflections and corner shadows for guessed depth, and one light effect for the whole look.</summary>
    private static void UnpackEffects()
    {
        foreach (var name in typeof(Shaders).Assembly.GetManifestResourceNames().Where(n => n.StartsWith("Shaders/") && n.EndsWith(".fx")).Select(n => n["Shaders/".Length..]))
            Unpack(name, Path.Combine(Folder, "reshade-shaders", "Shaders", name));
    }

    /// <summary>Brings an installation made by an older Blimpstrap up to date. Only while Unishade is closed.</summary>
    private static void Update()
    {
        if (Read("Blimpstrap", "Build") == Build) return;
        try
        {
            UnpackEffects(); // before the presets, which need them
            foreach (var name in OldPresets.Keys)
                if (Path.Combine(PresetFolder, name) is var file && File.Exists(file) && IsOldPreset(name, File.ReadAllBytes(file))) Unpack(name, file);
            if (InstalledVersion == "Mimi") Unpack("Unishade.exe", Exe);
            if (InstalledVersion == "Mimi" && RoShadeMenu) RoShadeMenu = true; // puts the current look in
            Write("Menu", "Quiet", "1"); // no icon next to the clock and no window of its own. The official version ignores it
            Write("Menu", "ShowDebugInfo", "0"); // the numbers in the corner of the game
            Write("Blimpstrap", "Build", Build);
        }
        catch (Exception ex) { Logger.Write(ex, "The shaders could not be updated"); } // the older ones still work
    }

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

    public static int ScreenRate()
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
        if (Preset.Length == 0) Preset = Presets().FirstOrDefault(p => p == (HasDepth ? "RoShade Glossy.ini" : "RoShade High.ini")) ?? Presets().FirstOrDefault() ?? "";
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
            if (!value || !File.Exists(file)) return;
            Unpack("OpenSans-SemiBold.ttf", Path.Combine(Folder, "roshade", "OpenSans-SemiBold.ttf"));
            File.WriteAllText(file, WithRoShadeStyle(File.ReadAllText(file)));
        }
    }

    /// <summary>The menu as RoShade's setup shipped it, with the names ReShade 6 uses now: panels, blue, round corners, font and size.</summary>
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
        using var style = new StreamReader(typeof(Shaders).Assembly.GetManifestResourceStream("Shaders/RoShadeMenu.txt")!);
        lines.AddRange(["", "[STYLE]", .. style.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), ""]);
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
