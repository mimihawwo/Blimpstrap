using System.Diagnostics;
using Microsoft.Win32;

namespace Mimistrap.Core;

/// <summary>
/// Puts Blimpstrap into its own folder and into Windows' list of apps, and takes it out again. Everything is for the current
/// user only, so it never needs admin rights.
/// </summary>
public static class Installation
{
    /// <summary>Settable so tests never touch the real entry.</summary>
    public static string RegistryKey { get; set; } = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Blimpstrap";

    public static bool IsInstalled => File.Exists(Paths.InstalledExe);
    public static bool RunsInstalled => Paths.Same(Environment.ProcessPath, Paths.InstalledExe);

    /// <summary>Copies the program, adds it to Windows' list, and moves existing shortcuts and website links over to the copy.</summary>
    /// <param name="source">Folder of the running program. Only its own files are copied, whatever else is in there.</param>
    public static void Install(string? source = null)
    {
        source ??= Path.GetDirectoryName(Environment.ProcessPath)!;
        var opensLinks = ProtocolHandler.IsRegistered();
        var shortcuts = Shortcuts.Ours();
        string target = Paths.AppTarget;
        string? old = !Paths.Same(Paths.App, target) && IsInstalled ? Paths.App : null;
        if (!Paths.Same(source, target))
        {
            Directory.CreateDirectory(target);
            var ours = ProgramFiles(source).ToList();
            foreach (var file in ProgramFiles(target)) // before anything changes, so a copy that is open is never half replaced
                File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose();
            foreach (var file in ours) File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            // the program can be one file or several, and what the new one doesn't have is left over from the old one
            foreach (var file in ProgramFiles(target).Where(f => !ours.Any(o => Path.GetFileName(o).Equals(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase)))) File.Delete(file);
        }
        Paths.AppFolder = target;
        var state = State.Load();
        state.AppFolder = target;
        if (old is not null) state.OldAppFolder = old;
        state.Save();

        using (var key = Registry.CurrentUser.CreateSubKey(RegistryKey))
        {
            key.SetValue("DisplayName", "Blimpstrap");
            key.SetValue("DisplayIcon", $"{Paths.InstalledExe},0");
            key.SetValue("DisplayVersion", typeof(Installation).Assembly.GetName().Version!.ToString(3));
            key.SetValue("Publisher", "Blimpstrap");
            key.SetValue("InstallLocation", Paths.App);
            key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            key.SetValue("EstimatedSize", (int)(new DirectoryInfo(Paths.App).EnumerateFiles().Sum(f => f.Length) / 1024), RegistryValueKind.DWord);
            key.SetValue("UninstallString", $"\"{Paths.InstalledExe}\" --uninstall");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        foreach (var s in shortcuts) Shortcuts.Retarget(s);
        if (opensLinks) ProtocolHandler.Register();
        RemoveOldCopy();
        Logger.Write("Blimpstrap installed");
    }

    /// <summary>Finds out where the program is installed. Call it once the settings are read.</summary>
    public static void Locate()
    {
        var state = State.Load();
        Paths.AppFolder = state.AppFolder;
        if (state.AppFolder is null) // the state may be lost, but Windows' list still knows
            using (var key = Registry.CurrentUser.OpenSubKey(RegistryKey))
                if (key?.GetValue("InstallLocation") is string at && Paths.Same(at, Path.GetDirectoryName(Environment.ProcessPath))) Paths.AppFolder = at;
        RobloxDeployment.MarkOlderInstalls();
        RemoveOldCopy();
    }

    /// <summary>After a move: deletes the program files in the former folder, or leaves that to the next start while they are in use.</summary>
    private static void RemoveOldCopy()
    {
        var state = State.Load();
        if (state.OldAppFolder is not { } old) return;
        if (Paths.Same(old, Path.GetDirectoryName(Environment.ProcessPath))) return;
        try
        {
            if (!Paths.Same(old, Paths.App) && Directory.Exists(old))
            {
                foreach (var file in ProgramFiles(old)) File.Delete(file);
                RemoveIfEmpty(old);
                if (Path.GetDirectoryName(old) is { } home && Paths.IsOwnFolder(home) && !Paths.Same(home, Paths.Base)) RemoveIfEmpty(home);
            }
            state.OldAppFolder = null;
            state.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Logger.Write(ex, "The former copy is still in use"); }
    }

    private static IEnumerable<string> ProgramFiles(string folder) => Directory.GetFiles(folder)
        .Where(f => Path.GetFileName(f) is var n && (n.StartsWith("Blimpstrap.", StringComparison.OrdinalIgnoreCase) || n is "DiscordRPC.dll" or "Newtonsoft.Json.dll"));

    public static Version Mine => typeof(Installation).Assembly.GetName().Version!;
    private static Version Of(string exe) => Version.TryParse(FileVersionInfo.GetVersionInfo(exe).FileVersion, out var v) ? v : new Version();

    /// <summary>The installed version when it is older than this program, otherwise null.</summary>
    public static Version? OlderInstalled() => IsInstalled && !RunsInstalled && Of(Paths.InstalledExe) is var there && there < Mine ? there : null;

    /// <summary>Asks open windows of the installed program to close, which may let the user save first. False while one stays open.</summary>
    public static async Task<bool> CloseInstalledAsync(TimeSpan wait)
    {
        var open = Process.GetProcessesByName("Blimpstrap").Where(p =>
        {
            try { return p.Id != Environment.ProcessId && Paths.Same(p.MainModule?.FileName, Paths.InstalledExe); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
        }).ToList();
        try
        {
            foreach (var p in open) p.CloseMainWindow();
            using var limit = new CancellationTokenSource(wait);
            foreach (var p in open) await p.WaitForExitAsync(limit.Token);
            return true;
        }
        catch (OperationCanceledException) { return false; }
        finally { foreach (var p in open) p.Dispose(); }
    }

    /// <summary>The same version built again also replaces the installed one, without asking. See <see cref="Views.UpdateWindow"/> for a new version.</summary>
    public static void RefreshSameVersion()
    {
        if (!IsInstalled || RunsInstalled) return;
        try
        {
            var mine = Path.GetDirectoryName(Environment.ProcessPath)!;
            if (Of(Environment.ProcessPath!) != Of(Paths.InstalledExe)) return;
            if (ProgramFiles(mine).All(f => new FileInfo(Path.Combine(Paths.App, Path.GetFileName(f))) is { Exists: true } there && there.LastWriteTimeUtc >= File.GetLastWriteTimeUtc(f))) return;
            Install();
        }
        catch (Exception ex) { Logger.Write(ex, "The installed copy could not be updated"); } // it may be open right now
    }

    /// <summary>Removes everything Blimpstrap made. Returns what could not be removed.</summary>
    /// <param name="everything">Also settings, mods, own files and history.</param>
    public static List<string> Uninstall(bool everything)
    {
        var left = new List<string>();
        void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception ex) { Logger.Write(ex, $"Uninstall: {what}"); left.Add(what); }
        }
        void Folder(string path) => Try(path, () => { if (Directory.Exists(path)) Directory.Delete(path, true); });
        void Files(string pattern) => Try(pattern, () => { if (Directory.Exists(Paths.Base)) foreach (var f in Directory.GetFiles(Paths.Base, pattern)) File.Delete(f); });

        Try("Shaders", Shaders.Stop);
        Try("Fleasion", () => { if (Fleasion.OursRunning() && LaunchController.RunningClients() == 0) Task.Run(() => Fleasion.CloseAsync()).Wait(TimeSpan.FromSeconds(25)); });
        Try("FastFlags in Fleasion", () =>
        {
            var state = State.Load();
            if (state.FleasionFlags.Count > 0 && File.Exists(Fleasion.SettingsFile)) Fleasion.SyncFlags(new(), state.FleasionFlags);
        });
        Try("Website links", ProtocolHandler.GiveBack);
        foreach (var s in Shortcuts.Ours()) Try(s.File, () => File.Delete(s.File));

        // the chosen folder may hold other things, so only our own part of it goes
        string versions = Paths.Versions, home = Path.GetDirectoryName(versions)!;
        Try(versions, () => RobloxDeployment.RemoveAll(versions));
        if (Paths.IsOwnFolder(home) && !Paths.Same(home, Paths.Base)) RemoveIfEmpty(home);
        foreach (var f in new[] { Paths.Tools, Paths.Downloads, Paths.ModBackups }) Folder(f);
        if (everything)
        {
            foreach (var f in new[] { Paths.Modifications, Paths.ModPacks, Paths.PresetFiles, Paths.Icons }) Folder(f);
            Files("Settings*.json");
            Files("History.json");
            Files("Background.*");
        }
        Files("State.json");
        Try("Windows' list of apps", () => Registry.CurrentUser.DeleteSubKeyTree(RegistryKey, false));
        Logger.Write($"Blimpstrap uninstalled, left over: {left.Count}");
        return left;
    }

    /// <summary>A running program can't delete itself, so a hidden command does it a moment after it has closed.</summary>
    public static void RemoveProgramAfterExit(bool everything)
    {
        var start = new ProcessStartInfo("cmd.exe") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() };
        // as variables, so no character in a user name can turn into part of the command
        start.Environment["BLIMP_APP"] = Paths.App;
        var home = Path.GetDirectoryName(Paths.App)!;
        start.Environment["BLIMP_HOME"] = home;
        start.Environment["BLIMP_LOGS"] = Paths.Logs;
        start.Environment["BLIMP_BASE"] = Paths.Base;
        start.Arguments = "/d /c ping -n 4 127.0.0.1 >nul & del /q \"%BLIMP_APP%\\Blimpstrap.*\" \"%BLIMP_APP%\\DiscordRPC.dll\" \"%BLIMP_APP%\\Newtonsoft.Json.dll\" & rmdir \"%BLIMP_APP%\""
            + (Paths.IsOwnFolder(home) ? " & rmdir \"%BLIMP_HOME%\"" : "") + (everything ? " & rmdir /s /q \"%BLIMP_LOGS%\"" : "") + " & rmdir \"%BLIMP_BASE%\"";
        Process.Start(start)?.Dispose();
    }

    private static void RemoveIfEmpty(string folder)
    {
        try { if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder); }
        catch (Exception ex) { Logger.Write(ex, "An empty folder stayed"); }
    }
}
