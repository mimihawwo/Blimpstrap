using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mimistrap.Core;

/// <summary>What Fleasion's makers say about it right now.</summary>
public record FleasionStatus(ToolRelease? Latest, bool? Works, string Notice);

/// <summary>
/// Installs, updates and starts Fleasion (GPL-3.0, github.com/fleasion/Fleasion) as its own program. It swaps assets while
/// Roblox downloads them, and passes on FastFlags that Roblox ignores in the normal settings file.
/// </summary>
public static class Fleasion
{
    public const string Repo = "fleasion/Fleasion";
    /// <summary>GitHub project with Mimi's own builds. Empty = there is none yet, so the user picks the file.</summary>
    public const string MimiRepo = "";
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
            if (System.Text.RegularExpressions.Regex.IsMatch(line, @"(does not|doesn't|not) (currently )?work|is (currently )?(broken|down|patched)|has patched", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                return (false, line.Replace("**", ""));
        return (true, "");
    }

    /// <summary>Mode "Auto" starts Fleasion only while its makers say it works, "Always" starts it regardless.</summary>
    public static bool ShouldStart(string mode, bool? works) => mode == "Always" || mode == "Auto" && works == true;

    public static async Task InstallAsync(ToolRelease release, Action<string> status, CancellationToken ct = default)
    {
        if (Running()) throw new InvalidOperationException("Close Fleasion first.");
        await ToolDownload.DownloadAsync(release, Exe, p => status($"Downloading Fleasion {release.Version}... {p:P0}"), ct);
        File.WriteAllText(VersionFile, release.Version);
        Logger.Write($"Fleasion {release.Version} installed");
    }

    /// <summary>Removes the program. Its own settings stay for the next time.</summary>
    public static void Uninstall()
    {
        // it takes its changes to Windows back when it closes normally, so it must not be killed
        if (Running()) throw new InvalidOperationException("Close Fleasion first: right-click its icon next to the clock and pick Exit.");
        if (Directory.Exists(Path.GetDirectoryName(Exe))) Directory.Delete(Path.GetDirectoryName(Exe)!, true);
        Logger.Write("Fleasion removed");
    }

    /// <summary>Uses a Fleasion.exe the user already has, for example a test version from its makers.</summary>
    public static void UseOwn(string file)
    {
        if (Running()) throw new InvalidOperationException("Close Fleasion first.");
        using (var check = File.OpenRead(file))
            if (check.Length < 1 << 20 || check.ReadByte() != 'M' || check.ReadByte() != 'Z') throw new InvalidDataException("This is not the Fleasion program. Pick the .exe file. If you have a ZIP, unpack it first.");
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

    /// <summary>
    /// Before a launch: update, hand over the flags, start it, wait until it listens. It must run before Roblox because it
    /// clears Roblox's download cache as it starts. A failure never stops Roblox. Returns whether Fleasion is in use.
    /// </summary>
    public static async Task<bool> PrepareAsync(Settings settings, State state, Action<string> status, CancellationToken ct)
    {
        if (settings.FleasionMode == "Off") return false;
        try
        {
            FleasionStatus? now = null;
            bool own = IsOwnFile;
            if (!own)
            {
                status("Checking Fleasion...");
                try { now = await CheckAsync(ct); }
                catch (Exception ex) when (!ct.IsCancellationRequested) { Logger.Write(ex, "Fleasion's page could not be read"); }
            }

            if (!own && !ShouldStart(settings.FleasionMode, now?.Works))
            {
                Logger.Write("Fleasion skipped: its makers say it does not work right now, or that could not be checked");
                return false;
            }
            if (Running()) return true; // started by hand, so its settings are left alone
            if (now?.Latest is { } latest && latest.Version != InstalledVersion) await InstallAsync(latest, status, ct);
            if (!IsInstalled) return false;

            state.FleasionFlags = SyncFlags(settings.ActiveFastFlags, state.FleasionFlags);
            status("Starting Fleasion...");
            Process.Start(new ProcessStartInfo(Exe, "--no-dashboard") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(Exe) })?.Dispose();
            for (int i = 0; i < 60; i++)
            {
                await Task.Delay(500, ct);
                if (Listening()) { await Task.Delay(1000, ct); return true; }
            }
            Logger.Write("Fleasion did not get ready in 30 seconds");
            return Running();
        }
        catch (Exception ex) when (!ct.IsCancellationRequested) { Logger.Write(ex, "Fleasion could not be used"); return false; }
    }

    private static bool Listening() => IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(e => e.Port == 58443);

    /// <summary>
    /// Copies flags Roblox would ignore into Fleasion's list. Flags that were added inside Fleasion stay, and only names
    /// from the previous sync are ever removed. Returns the names that were written.
    /// </summary>
    public static List<string> SyncFlags(JsonObject flags, IReadOnlyCollection<string> previous)
    {
        var wanted = flags.Where(f => FlagCatalog.Status(f.Key) == FlagStatus.Ignored).ToDictionary(f => f.Key, f => Text(f.Value));
        if (wanted.Count == 0 && previous.Count == 0) return new();

        var root = File.Exists(SettingsFile)
            ? JsonNode.Parse(File.ReadAllText(SettingsFile)) as JsonObject ?? throw new InvalidDataException("Fleasion's settings can't be read.")
            : new JsonObject();
        var list = root["custom_fflags"] as JsonObject ?? new JsonObject();
        foreach (var name in previous) if (!wanted.ContainsKey(name)) list.Remove(name);
        foreach (var (k, v) in wanted) list[k] = v;
        if (list.Parent is null) root["custom_fflags"] = list;
        if (wanted.Count > 0) root["custom_fflags_enabled"] = true;

        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
        var tmp = SettingsFile + ".tmp";
        File.WriteAllText(tmp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tmp, SettingsFile, true);
        return wanted.Keys.ToList();

        // Fleasion stores true/false the way Python writes them
        static string Text(JsonNode? n) => Flags.Text(n) switch { "true" => "True", "false" => "False", var t => t };
    }
}
