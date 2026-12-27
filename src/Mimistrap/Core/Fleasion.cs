using System.Diagnostics;
using System.IO.Pipes;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Mimistrap.Core;

/// <summary>What Fleasion's makers say about it right now.</summary>
public record FleasionStatus(ToolRelease? Latest, bool? Works, string Notice);

/// <summary>What happened to Fleasion before a launch.</summary>
public record FleasionStart(bool InUse)
{
    /// <summary>A Roblox window kept it open, so new flags may only count after everything was closed.</summary>
    public bool ChangedWhileOpen { get; init; }
    /// <summary>It was started for this launch and has flags to pass on: where its log began.</summary>
    public long? LogFrom { get; init; }
}

/// <summary>Why Fleasion is left out, and for which versions.</summary>
public class FleasionPause
{
    public string Roblox { get; set; } = "";
    public string Fleasion { get; set; } = "";
    public string Why { get; set; } = "";
    public bool Covers(string roblox, string fleasion) => Roblox == roblox && Fleasion == fleasion;
}

/// <summary>
/// Installs, updates and starts Fleasion (GPL-3.0, github.com/fleasion/Fleasion) as its own program. It swaps assets while
/// Roblox downloads them, and passes on FastFlags that Roblox ignores in the normal settings file.
/// </summary>
public static class Fleasion
{
    public const string Repo = "fleasion/Fleasion";
    private const string ControlPipe = "FleasionSingleInstanceControl";
    public static string Exe => Path.Combine(Paths.Tools, "Fleasion", "Fleasion.exe");
    private static string VersionFile => Path.Combine(Paths.Tools, "Fleasion", "version.txt");
    /// <summary>Fleasion's own settings. Settable so tests never touch the real file.</summary>
    public static string SettingsFile { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FleasionNT", "settings.json");

    public static bool IsInstalled => File.Exists(Exe);
    /// <summary>The user picked this file, so it is never replaced by a download and starts whenever Fleasion is on.</summary>
    public const string OwnFile = "own file";
    public static bool IsOwnFile => IsInstalled && InstalledVersion == OwnFile;
    public static string InstalledVersion => File.Exists(VersionFile) ? File.ReadAllText(VersionFile).Trim() : "";

    public static async Task<FleasionStatus> CheckAsync(CancellationToken ct = default)
    {
        var (works, notice) = ReadNotice(await ToolDownload.TextAsync($"https://raw.githubusercontent.com/{Repo}/main/README.md", ct));
        ToolRelease? release = null;
        // GitHub answers this only 60 times an hour. An installed copy can still be used without it.
        try { release = await ToolDownload.LatestAsync(Repo, @"^Fleasion-v[\d.]+-Windows\.exe$", ct); }
        catch (Exception ex) when (!ct.IsCancellationRequested) { Logger.Write(ex, "Fleasion's newest version could not be read"); }
        return new(release, works, notice);
    }

    /// <summary>Their README opens with a notice while Fleasion is broken.</summary>
    public static (bool Works, string Notice) ReadNotice(string readme)
    {
        var top = readme.Split("\n## ")[0];
        foreach (var line in top.Split('\n').Select(l => l.TrimStart('>', ' ').Trim()))
            if (Regex.IsMatch(line, @"(does not|doesn't|not) (currently )?work|is (currently )?(broken|down|patched)|has patched", RegexOptions.IgnoreCase))
                return (false, line.Replace("**", ""));
        return (true, "");
    }

    /// <summary>Mode "Auto" starts Fleasion only while its makers say it works, "Always" starts it regardless.</summary>
    public static bool ShouldStart(string mode, bool? works) => mode == "Always" || mode == "Auto" && works == true;

    public static async Task InstallAsync(ToolRelease release, Action<string> status, CancellationToken ct = default)
    {
        await Task.Run(CloseForChange, ct);
        await ToolDownload.DownloadAsync(release, Exe, p => status($"Downloading Fleasion {release.Version}... {p:P0}"), ct);
        File.WriteAllText(VersionFile, release.Version);
        Logger.Write($"Fleasion {release.Version} installed");
    }

    /// <summary>Removes the program. Its own settings stay for the next time.</summary>
    public static void Uninstall()
    {
        CloseForChange();
        if (Directory.Exists(Path.GetDirectoryName(Exe))) Directory.Delete(Path.GetDirectoryName(Exe)!, true);
        Logger.Write("Fleasion removed");
    }

    /// <summary>Uses a Fleasion.exe the user already has, for example a test version from its makers.</summary>
    public static void UseOwn(string file)
    {
        using (var check = File.OpenRead(file))
            if (check.Length < 1 << 20 || check.ReadByte() != 'M' || check.ReadByte() != 'Z') throw new InvalidDataException("This is not the Fleasion program. Pick the .exe file. If you have a ZIP, unpack it first.");
        CloseForChange();
        Directory.CreateDirectory(Path.GetDirectoryName(Exe)!);
        File.Copy(file, Exe, true);
        File.WriteAllText(VersionFile, OwnFile);
        Logger.Write("Fleasion: using the user's own file");
    }

    public static bool Running()
    {
        var all = Process.GetProcesses();
        try { return all.Any(p => p.ProcessName.StartsWith("Fleasion", StringComparison.OrdinalIgnoreCase)); }
        finally { foreach (var p in all) p.Dispose(); }
    }

    public static void Open() => Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(Exe) })?.Dispose();

    /// <summary>The player turned it on and has read what it can do to their account.</summary>
    public static bool IsOn(Settings s) => s.FleasionMode != "Off" && s.FleasionAccepted;

    /// <summary>
    /// Blimpstrap's version: the same official program, but without a window or an icon next to the clock. It starts and
    /// ends together with Roblox. A file the player picked runs the way its makers made it.
    /// </summary>
    public static bool IsHidden(Settings s) => s.FleasionVersion == "Blimpstrap" && !IsOwnFile;

    /// <summary>
    /// Before a launch: update, hand over the flags, start it, wait until it listens. It must run before Roblox because it
    /// clears Roblox's download cache as it starts. A failure never stops Roblox.
    /// </summary>
    /// <param name="roblox">The Roblox build that is about to start.</param>
    public static async Task<FleasionStart> PrepareAsync(Settings settings, State state, string roblox, Action<string> status, CancellationToken ct)
    {
        bool hidden = IsHidden(settings), idle = LaunchController.RunningClients() == 0;
        try
        {
            if (!IsOn(settings))
            {
                if (hidden && idle && OursRunning()) await CloseAsync(ct); // left over from a crash, and it would catch Roblox
                return new(false);
            }
            FleasionStatus? now = null;
            bool own = IsOwnFile;
            if (!own)
            {
                status("Checking Fleasion...");
                try { now = await CheckAsync(ct); }
                catch (Exception ex) when (!ct.IsCancellationRequested) { Logger.Write(ex, "Fleasion's page could not be read"); }
            }

            bool paused = settings.FleasionMode != "Always" && state.FleasionPause?.Covers(roblox, now?.Latest?.Version ?? InstalledVersion) == true;
            if (paused || !own && !ShouldStart(settings.FleasionMode, now?.Works))
            {
                Logger.Write(paused ? $"Fleasion skipped, it is paused: {state.FleasionPause!.Why}" : "Fleasion skipped: its makers say it does not work right now, or that could not be checked");
                if (idle && OursRunning()) await CloseAsync(ct); // an open one takes every Roblox that starts
                return new(false);
            }
            if (!idle) // it closes Roblox windows when it starts, so an open one stays and a missing one is not started
            {
                if (!Running()) return new(false);
                return new(true) { ChangedWhileOpen = UpdateRunning(settings, state) };
            }
            if (Running() && !await CloseAsync(ct)) return new(true) { ChangedWhileOpen = UpdateRunning(settings, state) };
            if (now?.Latest is { } latest && latest.Version != InstalledVersion) await InstallAsync(latest, status, ct);
            if (!IsInstalled) return new(false);

            state.FleasionFlags = SyncFlags(settings.ActiveFastFlags, state.FleasionFlags);
            if (hidden && !SetUpHidden()) { Logger.Write("Fleasion has nothing to do, so it stays closed"); return new(false); }
            status("Starting Fleasion...");
            var log = LogLength();
            Process.Start(StartInfo(hidden))?.Dispose();
            for (int i = 0; i < 60; i++)
            {
                await Task.Delay(500, ct);
                if (!Listening()) continue;
                await Task.Delay(1000, ct);
                return new(true) { LogFrom = state.FleasionFlags.Count > 0 ? log : null };
            }
            Logger.Write("Fleasion did not get ready in 30 seconds");
            if (!hidden) return new(Running());
            await CloseAsync(ct); // nobody could see what it is waiting for
            return new(false);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested) { Logger.Write(ex, "Fleasion could not be used"); return new(false); }
    }

    /// <summary>Its window system has a mode that draws nothing. It is part of the official program.</summary>
    public static ProcessStartInfo StartInfo(bool hidden)
    {
        var start = new ProcessStartInfo(Exe, "--no-dashboard") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(Exe) };
        if (hidden) start.Environment["QT_QPA_PLATFORM"] = "offscreen";
        return start;
    }

    /// <summary>
    /// Asks Fleasion to quit, the same way a second copy of it does. It is never killed, because it takes its changes to
    /// Windows back only when it closes normally. It also closes the Roblox windows it looks after.
    /// </summary>
    public static async Task<bool> CloseAsync(CancellationToken ct = default)
    {
        if (!Running()) return true;
        try
        {
            using var pipe = new NamedPipeClientStream(".", ControlPipe, PipeDirection.InOut, PipeOptions.Asynchronous);
            await pipe.ConnectAsync(3000, ct);
            await pipe.WriteAsync("quit\n"u8.ToArray(), ct);
            await pipe.FlushAsync(ct);
            for (int i = 0; i < 100 && Running(); i++) await Task.Delay(200, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested) { Logger.Write(ex, "Fleasion could not be asked to close"); }
        var closed = !Running();
        Logger.Write(closed ? "Fleasion closed" : "Fleasion is still open");
        return closed;
    }

    /// <summary>Closes it before its file is changed. With Roblox open that would end the game.</summary>
    private static void CloseForChange()
    {
        if (Running() && LaunchController.RunningClients() == 0) Task.Run(() => CloseAsync()).Wait(TimeSpan.FromSeconds(25));
        if (Running()) throw new InvalidOperationException("Fleasion is in use. Close Roblox first, then try again.");
    }

    /// <summary>Whether the copy from this launcher is open, and not one the player installed on their own.</summary>
    public static bool OursRunning()
    {
        var all = Process.GetProcessesByName("Fleasion");
        try { return all.Any(p => { try { return Paths.Same(p.MainModule!.FileName, Exe); } catch { return false; } }); }
        finally { foreach (var p in all) p.Dispose(); }
    }

    /// <summary>
    /// Held while a launch needs Fleasion, so a session that ends at the same moment does not close it. Windows forgets it
    /// when the last launcher that uses it ends.
    /// </summary>
    public static Semaphore Gate() => new(1, 1, "Mimistrap_Fleasion");

    /// <summary>The hidden one has no window to change these in. Returns whether it has anything to do.</summary>
    public static bool SetUpHidden()
    {
        if (Read() is not { } root) return false;
        bool changed = Set(root, "proxy_features_enabled", true) | Set(root, "proxy_mode", "env");
        if (changed) Write(root);
        return HasWork(root);
    }

    /// <summary>Flags, or swapped skins and sounds that were set up in the official app.</summary>
    private static bool HasWork(JsonObject root) =>
        (root["custom_fflags_enabled"] as JsonValue)?.TryGetValue(out bool on) == true && on && root["custom_fflags"] is JsonObject { Count: > 0 } || HasSwaps(root);
    private static bool HasSwaps(JsonObject root) => root["enabled_configs"] is JsonArray { Count: > 0 };
    public static bool HasSwaps()
    {
        try { return Read() is { } root && HasSwaps(root); }
        catch (Exception ex) { Logger.Write(ex, "Fleasion's settings could not be read"); return false; }
    }

    // --- does it work? ---

    private static string LogFile => Path.Combine(Path.GetDirectoryName(SettingsFile)!, "logs", "fleasion.log");
    private static long LogLength() => File.Exists(LogFile) ? new FileInfo(LogFile).Length : 0;

    /// <summary>
    /// Reads Fleasion's own log of this launch. True: it reached Roblox's settings, which carry the flags. False: it waited
    /// for them and never could read them. Null: the log says neither.
    /// </summary>
    public static bool? Reached(string log) =>
        Regex.IsMatch(log, @"decrypted application traffic for clientsettings(cdn)?\.roblox\.com") ? true
        : log.Contains("awaiting routed application traffic") ? false : null;

    /// <summary>Waits for proof that the flags arrive. Roblox asks for its settings right after it starts.</summary>
    public static async Task<bool?> ReachedAsync(long from, Process roblox, CancellationToken ct)
    {
        bool? result = null;
        for (int i = 0; i < 90 && !roblox.HasExited; i++)
        {
            try
            {
                using var file = new FileStream(LogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (file.Length >= from) file.Position = from; // shorter: a new log was started
                result = Reached(await new StreamReader(file).ReadToEndAsync(ct));
                if (result == true) return true;
            }
            catch (IOException) { }
            await Task.Delay(1000, ct);
        }
        return roblox.HasExited ? null : result;
    }

    /// <summary>Roblox starts without Fleasion from now on, until one of the two gets an update or the player decides otherwise.</summary>
    public static void Pause(string why)
    {
        var state = State.Load();
        state.FleasionPause = new() { Roblox = state.InstalledVersionGuid ?? "", Fleasion = InstalledVersion, Why = why };
        state.Save();
        Logger.Write($"Fleasion paused: {why}");
    }

    /// <summary>
    /// Hands the flags to a Fleasion that stays open. Never throws. Returns whether its settings changed.
    /// </summary>
    public static bool UpdateRunning(Settings settings, State state)
    {
        try
        {
            state.FleasionFlags = SyncFlags(settings.ActiveFastFlags, state.FleasionFlags, out var changed);
            if (changed) Logger.Write("Fleasion was already open and got other flags, which may only count after a restart");
            return changed;
        }
        catch (Exception ex) { Logger.Write(ex, "The flags could not be handed to the open Fleasion"); return false; }
    }

    private static bool Listening() => IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(e => e.Port == 58443);

    /// <summary>
    /// Copies flags Roblox would ignore into Fleasion's list. Flags that were added inside Fleasion stay, and only names
    /// from the previous sync are ever removed. Returns the names that were written.
    /// </summary>
    public static List<string> SyncFlags(JsonObject flags, IReadOnlyCollection<string> previous) => SyncFlags(flags, previous, out _);

    /// <inheritdoc cref="SyncFlags(JsonObject, IReadOnlyCollection{string})"/>
    /// <param name="changed">Whether Fleasion's settings were different. If not, the file is left alone.</param>
    public static List<string> SyncFlags(JsonObject flags, IReadOnlyCollection<string> previous, out bool changed)
    {
        changed = false;
        var wanted = flags.Where(f => FlagCatalog.Status(f.Key) == FlagStatus.Ignored).ToDictionary(f => f.Key, f => Text(f.Value));
        foreach (var test in wanted.Keys.Select(EnginePresets.TestEntry).OfType<string>().ToList()) wanted.TryAdd(test, "False");
        if (wanted.Count == 0 && previous.Count == 0) return new();

        var root = Read() ?? new JsonObject();
        var list = root["custom_fflags"] as JsonObject ?? new JsonObject();
        foreach (var name in previous) if (!wanted.ContainsKey(name)) changed |= list.Remove(name);
        foreach (var (k, v) in wanted) changed |= Set(list, k, v);
        if (wanted.Count > 0) changed |= Set(root, "custom_fflags_enabled", true);
        if (!changed) return wanted.Keys.ToList();
        if (list.Parent is null) root["custom_fflags"] = list;

        Write(root);
        return wanted.Keys.ToList();

        // Fleasion stores true/false the way Python writes them
        static string Text(JsonNode? n) => Flags.Text(n) switch { "true" => "True", "false" => "False", var t => t };
    }

    private static JsonObject? Read() => !File.Exists(SettingsFile) ? null
        : JsonNode.Parse(File.ReadAllText(SettingsFile)) as JsonObject ?? throw new InvalidDataException("Fleasion's settings can't be read.");

    private static void Write(JsonObject root)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
        var tmp = SettingsFile + ".tmp";
        File.WriteAllText(tmp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tmp, SettingsFile, true);
    }

    private static bool Set(JsonObject o, string name, JsonNode value)
    {
        if (JsonNode.DeepEquals(o[name], value)) return false;
        o[name] = value;
        return true;
    }
}
