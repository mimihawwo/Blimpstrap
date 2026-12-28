using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

namespace Mimistrap.Core;

/// <summary>
/// BlimpShade: ReShade loaded inside Roblox itself. Based on Luminex Shaders (MIT), renamed and with native depth
/// capture fixed so RoShade's SSR, MXAO and DOF use the game's real depth buffer. The full ReShade runtime is
/// BlimpShadeReShadeRuntime.dll; BlimpShadeRuntime.dll only loads and supplies depth to it.
/// </summary>
public static class BlimpShade
{
    public const string Repo = "10reasonsto10/Luminex-Shaders";
    public static string Folder => Path.Combine(Paths.Tools, "BlimpShade");
    private static string Loader => Path.Combine(Folder, "BlimpShadeLoader.exe");
    private static string RuntimeDll => Path.Combine(Folder, "BlimpShadeRuntime.dll");
    private static string ReShadeDll => Path.Combine(Folder, "BlimpShadeReShadeRuntime.dll");
    private static string ReShadeIni => Path.Combine(Folder, "ReShade.ini");
    public static string PresetFolder => Path.Combine(Folder, "presets");
    private const string ResourcePrefix = "BlimpShade/";
    /// <summary>Bump when the bundled RoShade preset files change, so existing installs receive them once.</summary>
    private const string PresetRevision = "4";
    private static string PresetRevisionFile => Path.Combine(PresetFolder, ".preset-revision");
    /// <summary>Presets bundled by older builds that were duplicates or unused. Removed once when the preset revision changes.</summary>
    private static readonly string[] RetiredPresets =
    [
        "Older RoShade High.ini", "Older RoShade Low.ini", "Older RoShade Medium.ini",
        "Original Glossy.ini", "Original Greenscreen.ini", "Original RoShade High.ini",
        "Original RoShade Low.ini", "Original RoShade Medium.ini", "Original Snow.ini", "Original Very Glossy.ini",
        "RoShade Depth Cinematic (no Vividity).ini", "RoShade Depth Glossy (no Vividity).ini",
    ];

    public static bool IsInstalled => File.Exists(Loader) && File.Exists(RuntimeDll) && File.Exists(ReShadeDll)
        && File.Exists(ReShadeIni) && Directory.Exists(Path.Combine(Folder, "reshade-shaders", "Shaders"));

    /// <summary>Copies BlimpShade, its ReShade runtime, RoShade presets, shaders and textures out of Blimpstrap.</summary>
    public static void Install(Settings settings)
    {
        if (LaunchController.RunningClients() > 0) throw new InvalidOperationException("Close Roblox first.");
        Directory.CreateDirectory(Folder);
        bool refreshPresets = ReadPresetRevision() != PresetRevision;
        var assembly = typeof(BlimpShade).Assembly;
        foreach (var resource in assembly.GetManifestResourceNames()
                     .Select(normalized => (name: normalized, normalized: normalized.Replace('\\', '/')))
                     .Where(r => r.normalized.StartsWith(ResourcePrefix, StringComparison.Ordinal)))
        {
            var relative = resource.normalized[ResourcePrefix.Length..];
            if (relative.Length == 0) continue;
            var target = Path.Combine(Folder, relative.Replace('/', Path.DirectorySeparatorChar));
            // Presets are kept unless a new bundled set replaces them once. ReShade.ini is only created once.
            bool keep = relative.Equals("ReShade.ini", StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith("presets/", StringComparison.OrdinalIgnoreCase) && !refreshPresets;
            if (keep && File.Exists(target)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var from = assembly.GetManifestResourceStream(resource.name)!;
            using var to = File.Create(target);
            from.CopyTo(to);
        }
        if (refreshPresets)
        {
            foreach (var name in RetiredPresets)
                try { File.Delete(Path.Combine(PresetFolder, name)); } catch (IOException) { }
            WritePresetRevision();
        }
        UpdateBundledPresets();
        ApplyKeys(settings);
        Logger.Write("BlimpShade installed");
    }

    /// <summary>Removes BlimpShade and its bundled files. Presets stay for the next time.</summary>
    public static void Uninstall()
    {
        if (LaunchController.RunningClients() > 0) throw new InvalidOperationException("Close Roblox first.");
        if (!Directory.Exists(Folder)) return;
        foreach (var file in Directory.GetFiles(Folder)) File.Delete(file);
        foreach (var directory in Directory.GetDirectories(Folder))
            if (!Paths.Same(directory, PresetFolder)) Directory.Delete(directory, true);
        Logger.Write("BlimpShade removed");
    }

    public static void Configure(Settings settings)
    {
        if (!Directory.Exists(Folder)) return;
        bool created = !File.Exists(ReShadeIni);
        if (created) Unpack("ReShade.ini", ReShadeIni);
        UpdateBundledPresets();
        // Only write default keys when creating ReShade.ini or when a key entry is missing,
        // so keybinds changed inside ReShade's own Settings tab are never overwritten on launch.
        if (created) { ApplyKeys(settings); return; }
        var ini = File.ReadAllText(ReShadeIni);
        bool changed = false;
        if (string.IsNullOrWhiteSpace(GetIniValue(ini, "INPUT", "KeyOverlay")))
        {
            ini = SetIniValue(ini, "INPUT", "KeyOverlay", KeyData(settings.BlimpShadeMenuKey));
            changed = true;
        }
        if (string.IsNullOrWhiteSpace(GetIniValue(ini, "INPUT", "KeyEffects")))
        {
            ini = SetIniValue(ini, "INPUT", "KeyEffects", KeyData(settings.BlimpShadeSwitchKey));
            changed = true;
        }
        if (changed) File.WriteAllText(ReShadeIni, ini);
    }

    private static string ReadPresetRevision()
    {
        try { return File.Exists(PresetRevisionFile) ? File.ReadAllText(PresetRevisionFile).Trim() : ""; }
        catch (IOException) { return ""; }
    }

    private static void WritePresetRevision()
    {
        Directory.CreateDirectory(PresetFolder);
        File.WriteAllText(PresetRevisionFile, PresetRevision);
    }

    /// <summary>Replaces the bundled presets once for a new preset revision, so old installs get the glossy ones.</summary>
    private static void UpdateBundledPresets()
    {
        if (ReadPresetRevision() == PresetRevision) return;
        var assembly = typeof(BlimpShade).Assembly;
        foreach (var resource in assembly.GetManifestResourceNames()
                     .Select(normalized => (name: normalized, normalized: normalized.Replace('\\', '/')))
                     .Where(r => r.normalized.StartsWith(ResourcePrefix + "presets/", StringComparison.OrdinalIgnoreCase)))
        {
            var relative = resource.normalized[(ResourcePrefix + "presets/").Length..];
            if (relative.Length == 0) continue;
            var target = Path.Combine(PresetFolder, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var from = assembly.GetManifestResourceStream(resource.name)!;
            using var to = File.Create(target);
            from.CopyTo(to);
        }
        foreach (var name in RetiredPresets)
            try { File.Delete(Path.Combine(PresetFolder, name)); } catch (IOException) { }
        WritePresetRevision();
        Logger.Write("BlimpShade presets updated to revision " + PresetRevision);
    }

    /// <summary>Writes the menu and effects keys into ReShade's own settings.</summary>
    public static void ApplyKeys(Settings settings)
    {
        if (!File.Exists(ReShadeIni)) return;
        var menu = KeyData(settings.BlimpShadeMenuKey);
        var toggle = KeyData(settings.BlimpShadeSwitchKey);
        var ini = File.ReadAllText(ReShadeIni);
        ini = SetIniValue(ini, "INPUT", "KeyOverlay", menu);
        ini = SetIniValue(ini, "INPUT", "KeyEffects", toggle);
        ini = SetIniValue(ini, "INPUT", "ForceShortcutModifiers", "1");
        File.WriteAllText(ReShadeIni, ini);
    }

    /// <summary>ReShade shortcut value: virtual key, Ctrl, Shift, Alt. For example Home = 36,0,0,0.</summary>
    public static string KeyData(string key)
    {
        var (vk, ctrl, shift, alt) = ParseKey(key);
        return $"{vk},{(ctrl ? 1 : 0)},{(shift ? 1 : 0)},{(alt ? 1 : 0)}";
    }

    private static (int Vk, bool Ctrl, bool Shift, bool Alt) ParseKey(string key)
    {
        bool ctrl = false, shift = false, alt = false;
        var name = key;
        var parts = key.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length > 1)
        {
            name = parts[^1];
            foreach (var part in parts.Take(parts.Length - 1))
                switch (part.ToLowerInvariant())
                {
                    case "ctrl" or "control": ctrl = true; break;
                    case "shift": shift = true; break;
                    case "alt": alt = true; break;
                    default: throw new InvalidOperationException($"{key} is not a key BlimpShade knows.");
                }
        }
        var vk = name.ToLowerInvariant() switch
        {
            "home" => 0x24,
            "end" => 0x23,
            "insert" => 0x2D,
            "delete" => 0x2E,
            "pageup" => 0x21,
            "pagedown" => 0x22,
            "pause" => 0x13,
            "scrolllock" => 0x91,
            "f2" => 0x71,
            "f4" => 0x73,
            "f6" => 0x75,
            "f7" => 0x76,
            "f8" => 0x77,
            "f9" => 0x78,
            "f10" => 0x79,
            _ => throw new InvalidOperationException($"{key} is not a key BlimpShade knows."),
        };
        return (vk, ctrl, shift, alt);
    }

    /// <summary>Reads a key tuple from ReShade.ini, falling back to Blimpstrap's setting when missing.</summary>
    public static string ReadKeyData(string iniKey, string fallback)
    {
        if (File.Exists(ReShadeIni))
        {
            var raw = GetIniValue(File.ReadAllText(ReShadeIni), "INPUT", iniKey);
            if (!string.IsNullOrWhiteSpace(raw) && TryParseKeyData(raw, out _)) return raw.Trim();
        }
        return KeyData(fallback);
    }

    /// <summary>Turns a ReShade key value like 36,0,0,0 into a readable name like Home when known.</summary>
    public static string? KeyNameFromData(string data)
    {
        if (!TryParseKeyData(data, out var parsed) || parsed.Vk == 0) return null;
        var baseName = parsed.Vk switch
        {
            0x24 => "Home", 0x23 => "End", 0x2D => "Insert", 0x2E => "Delete",
            0x21 => "PageUp", 0x22 => "PageDown", 0x13 => "Pause", 0x91 => "ScrollLock",
            0x71 => "F2", 0x73 => "F4", 0x75 => "F6", 0x76 => "F7", 0x77 => "F8", 0x78 => "F9", 0x79 => "F10",
            >= 0x70 and <= 0x7B => $"F{parsed.Vk - 0x6F}",
            >= 0x41 and <= 0x5A => ((char)parsed.Vk).ToString(),
            >= 0x30 and <= 0x39 => ((char)parsed.Vk).ToString(),
            _ => null,
        };
        if (baseName is null) return null;
        var parts = new List<string>();
        if (parsed.Ctrl) parts.Add("Ctrl");
        if (parsed.Shift) parts.Add("Shift");
        if (parsed.Alt) parts.Add("Alt");
        parts.Add(baseName);
        return string.Join('+', parts);
    }

    private static bool TryParseKeyData(string data, out (int Vk, bool Ctrl, bool Shift, bool Alt) parsed)
    {
        parsed = default;
        var parts = data.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length < 4 || !int.TryParse(parts[0], out var vk) || vk < 0 || vk > 255) return false;
        parsed = (vk, parts[1] == "1", parts[2] == "1", parts[3] == "1");
        return true;
    }

    /// <summary>Opens or closes ReShade's menu over the game, the same as pressing the menu key.</summary>
    public static void OpenMenu(Settings settings) => PressData(ReadKeyData("KeyOverlay", settings.BlimpShadeMenuKey));

    /// <summary>Turns all effects on or off, the same as pressing the effects key.</summary>
    public static void Switch(Settings settings) => PressData(ReadKeyData("KeyEffects", settings.BlimpShadeSwitchKey));

    private static void PressData(string data)
    {
        if (!TryParseKeyData(data, out var key) || key.Vk == 0)
            throw new InvalidOperationException("No key is set in ReShade.");
        var (pid, window) = RobloxWindow();
        var (vk, ctrl, shift, alt) = key;
        AllowSetForegroundWindow(pid);
        // ReShade notices shortcuts during Present. Hold the key for a few frames so one is always seen,
        // then release it in the order a real keyboard would.
        if (ctrl) PostMessage(window, 0x0100 /* WM_KEYDOWN */, 0x11 /* VK_CONTROL */, 1);
        if (shift) PostMessage(window, 0x0100, 0x10 /* VK_SHIFT */, 1);
        if (alt) PostMessage(window, 0x0100, 0x12 /* VK_MENU */, 1);
        PostMessage(window, 0x0100, vk, 1);
        Thread.Sleep(140);
        PostMessage(window, 0x0101 /* WM_KEYUP */, vk, unchecked((nint)0xC0000001));
        if (alt) PostMessage(window, 0x0101, 0x12, unchecked((nint)0xC0000001));
        if (shift) PostMessage(window, 0x0101, 0x10, unchecked((nint)0xC0000001));
        if (ctrl) PostMessage(window, 0x0101, 0x11, unchecked((nint)0xC0000001));
    }

    private static (int Pid, nint Window) RobloxWindow()
    {
        var foreground = GetForegroundWindow();
        (int Pid, nint Window) first = default;
        foreach (var process in Process.GetProcessesByName("RobloxPlayerBeta"))
            try
            {
                if (process.MainWindowHandle == 0) continue;
                var found = (process.Id, process.MainWindowHandle);
                if (found.MainWindowHandle == foreground) return found;
                if (first.Window == 0) first = found;
            }
            finally { process.Dispose(); }
        if (first.Window == 0) throw new InvalidOperationException("Start Roblox first. BlimpShade runs inside it.");
        return first;
    }

    /// <summary>
    /// Checks the user's patched-Roblox confirmation for the build that is about to start. Turns BlimpShade off
    /// when Roblox changed since it was confirmed, and remembers the build that was accepted on the first launch.
    /// </summary>
    public static bool ConfirmPatchedForLaunch(Settings settings, State state, string versionGuid)
    {
        if (settings.ShadersVersion == "Official" || !settings.ShadersPatched) return false;
        if (state.BlimpShadePatchedVersion is { } accepted && accepted != versionGuid)
        {
            settings.ShadersPatched = false;
            settings.Save();
            Logger.Write($"Roblox updated ({accepted} -> {versionGuid}); BlimpShade auto-inject switched off until the user confirms the new build is patched");
            return false;
        }
        if (state.BlimpShadePatchedVersion is null)
        {
            state.BlimpShadePatchedVersion = versionGuid;
            state.Save();
            Logger.Write($"BlimpShade: patched Roblox confirmed for {versionGuid}");
        }
        return true;
    }

    /// <summary>Waits for Roblox's window, then runs BlimpShadeLoader elevated so it can load BlimpShade into it.</summary>
    public static async Task<(bool Ok, string Error)> InjectWhenReadyAsync(Process roblox, CancellationToken ct = default)
    {
        try
        {
            if (!IsInstalled) return (false, "BlimpShade is not installed.");
            bool ready = false;
            for (int i = 0; i < 180 && !ct.IsCancellationRequested; i++)
            {
                try
                {
                    if (roblox.HasExited) return (false, "Roblox closed before BlimpShade could be injected.");
                    roblox.Refresh();
                    if (roblox.MainWindowHandle != 0) { ready = true; break; }
                }
                catch (InvalidOperationException) { return (false, "Roblox closed before BlimpShade could be injected."); }
                await Task.Delay(250, ct);
            }
            if (!ready) return (false, "Roblox took too long to open a window for BlimpShade.");
            await Task.Delay(1500, ct); // let Roblox create its swap chain before ReShade hooks it
            try { if (roblox.HasExited) return (false, "Roblox closed before BlimpShade could be injected."); }
            catch (InvalidOperationException) { return (false, "Roblox closed before BlimpShade could be injected."); }

            var (code, cancelled) = await RunLoaderAsync(roblox.Id, elevated: false, ct);
            if (cancelled) return (false, "The administrator prompt was cancelled. Accept it to use BlimpShade.");
            // Normally Roblox lets a normal program inject; only protected/elevated cases need the UAC prompt.
            if (code is 5 or 10 && !IsElevated())
            {
                (code, cancelled) = await RunLoaderAsync(roblox.Id, elevated: true, ct);
                if (cancelled) return (false, "The administrator prompt was cancelled. Accept it to use BlimpShade.");
            }
            if (code != 0) return (false, $"BlimpShadeLoader could not load into Roblox (code {code}). Check that this Roblox build is patched.");
            Logger.Write($"BlimpShade injected into Roblox PID {roblox.Id}");
            return (true, "");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Logger.Write(ex, "BlimpShade could not be injected");
            if (ex is System.ComponentModel.Win32Exception { NativeErrorCode: 1223 })
                return (false, "The administrator prompt was cancelled. Accept it to use BlimpShade.");
            return (false, ex.Message);
        }
    }

    private static async Task<(int Code, bool Cancelled)> RunLoaderAsync(int pid, bool elevated, CancellationToken ct)
    {
        var start = new ProcessStartInfo
        {
            FileName = Loader,
            WorkingDirectory = Folder,
            UseShellExecute = elevated,
            Verb = elevated ? "runas" : "",
            WindowStyle = ProcessWindowStyle.Hidden,
            CreateNoWindow = !elevated,
        };
        start.ArgumentList.Add(pid.ToString());
        start.ArgumentList.Add(RuntimeDll);
        try
        {
            using var loader = Process.Start(start);
            if (loader is null) return (-1, false);
            await loader.WaitForExitAsync(ct);
            return (loader.ExitCode, false);
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return (-1, true);
        }
    }

    public static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    public static List<string> Presets() => Directory.Exists(PresetFolder)
        ? Directory.GetFiles(PresetFolder, "*.ini", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(PresetFolder, f)).Order(StringComparer.OrdinalIgnoreCase).ToList()
        : new();

    public static string AddPreset(string file)
    {
        if (!File.ReadLines(file).Take(400).Any(l => l.TrimStart().StartsWith("Techniques", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("That file is not a ReShade preset.");
        Directory.CreateDirectory(PresetFolder);
        var name = Path.GetFileName(file);
        var target = Path.Combine(PresetFolder, name);
        for (int i = 2; File.Exists(target); i++)
            target = Path.Combine(PresetFolder, name = $"{Path.GetFileNameWithoutExtension(file)} {i}.ini");
        File.Copy(file, target);
        return name;
    }

    private static void Unpack(string relative, string target)
    {
        var assembly = typeof(BlimpShade).Assembly;
        var name = assembly.GetManifestResourceNames().FirstOrDefault(n => n.Replace('\\', '/').Equals(ResourcePrefix + relative, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"BlimpShade's {relative} is missing from this build.");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        using var from = assembly.GetManifestResourceStream(name)!;
        using var to = File.Create(target);
        from.CopyTo(to);
    }

    public static string? GetIniValue(string ini, string section, string key)
    {
        var lines = ini.Replace("\r\n", "\n").Split('\n');
        int start = Array.FindIndex(lines, l => l.Trim().Equals($"[{section}]", StringComparison.OrdinalIgnoreCase));
        if (start < 0) return null;
        int end = Array.FindIndex(lines, start + 1, l => l.TrimStart().StartsWith('['));
        if (end < 0) end = lines.Length;
        for (int i = start + 1; i < end; i++)
        {
            var eq = lines[i].IndexOf('=');
            if (eq > 0 && lines[i][..eq].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                return lines[i][(eq + 1)..].Trim();
        }
        return null;
    }

    public static string SetIniValue(string ini, string section, string key, string value)
    {
        var newline = ini.Contains("\r\n") ? "\r\n" : "\n";
        var lines = ini.Replace("\r\n", "\n").Split('\n').ToList();
        int start = lines.FindIndex(l => l.Trim().Equals($"[{section}]", StringComparison.OrdinalIgnoreCase));
        if (start < 0)
        {
            if (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
            lines.Add($"[{section}]");
            lines.Add($"{key}={value}");
            return string.Join(newline, lines) + newline;
        }
        int end = lines.FindIndex(start + 1, l => l.TrimStart().StartsWith('['));
        if (end < 0) end = lines.Count;
        int found = lines.FindIndex(start + 1, end - start - 1, l => l.Split('=')[0].Trim().Equals(key, StringComparison.OrdinalIgnoreCase));
        if (found >= 0) lines[found] = $"{key}={value}";
        else lines.Insert(end, $"{key}={value}");
        return string.Join(newline, lines);
    }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool PostMessage(nint h, uint msg, nint w, nint l);
    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int pid);
}
