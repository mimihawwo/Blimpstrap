using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mimistrap.Core;

/// <summary>
/// Places mod files in the Roblox folder and puts Roblox's own files back when they are no longer wanted.
/// Layers, last one wins: mod packs in list order, Classic Roblox choices, the loose Modifications folder.
/// Originals and the list of changed files live inside the version folder, so an update or repair starts clean.
/// </summary>
public static class Modifications
{
    private const string StoreName = ".mimistrap";
    private static readonly StringComparer IgnoreCase = StringComparer.OrdinalIgnoreCase;
    private static readonly HashSet<string> Programs = new(IgnoreCase)
        { ".exe", ".dll", ".sys", ".com", ".scr", ".bat", ".cmd", ".ps1", ".vbs", ".js", ".msi", ".lnk" };

    /// <summary>A file that can't be changed, for example because Roblox has it open, is skipped and tried again at the next launch.</summary>
    public static void Apply(string versionGuid, State state, Settings settings)
    {
        var version = RobloxDeployment.VersionDirectory(versionGuid);
        var store = Path.Combine(version, StoreName);
        var list = Path.Combine(store, "changed.json");
        string Target(string f) => Path.Combine(version, f);
        string Original(string f) => Path.Combine(store, "originals", f);

        // changed file -> true when Roblox has its own version of it
        var changed = new Dictionary<string, bool>(IgnoreCase);
        try
        {
            if (File.Exists(list)) changed = new(JsonSerializer.Deserialize<Dictionary<string, bool>>(File.ReadAllText(list))!, IgnoreCase);
            else TakeOver(versionGuid, state, changed, Original);
        }
        catch (Exception ex)
        {
            Logger.Write(ex, "The list of modded files can't be read, Roblox is installed again next time");
            state.Reinstall = true;
            return; // originals are unknown, so change nothing
        }

        var families = ModPacks.FilesIn(Target(ModPresets.FontFamilies))
            .Where(f => changed.GetValueOrDefault(Path.Combine(ModPresets.FontFamilies, f), true)).ToList();
        // only a file that was replaced has a copy there
        var wanted = Wanted(settings, families, f => File.ReadAllBytes(File.Exists(Original(f)) ? Original(f) : Target(f)));

        if (changed.Count > 0 || wanted.Count > 0)
        {
            // 1. put back what is no longer wanted
            var restored = new List<string>();
            foreach (var (file, hadOriginal) in changed.Where(c => !wanted.ContainsKey(c.Key)).ToList())
                if (Try("put back", file, () =>
                    {
                        if (!hadOriginal) { if (File.Exists(Target(file))) File.Delete(Target(file)); }
                        else if (File.Exists(Original(file))) Write(store, Target(file), File.ReadAllBytes(Original(file)));
                        else { Logger.Write($"The original of {file} is gone, Roblox is installed again next time"); state.Reinstall = true; }
                    }))
                {
                    changed.Remove(file);
                    restored.Add(file);
                }

            // 2. keep originals, and write the list before placing anything, so a crash can always be undone
            foreach (var file in wanted.Keys.Where(f => !changed.ContainsKey(f)).ToList())
            {
                bool exists = File.Exists(Target(file));
                if (!exists || Try("back up", file, () => Write(store, Original(file), File.ReadAllBytes(Target(file))))) changed[file] = exists;
                else wanted.Remove(file);
            }
            Write(store, list, JsonSerializer.SerializeToUtf8Bytes(changed));
            foreach (var file in restored.Where(f => File.Exists(Original(f)))) Try("clean up", file, () => File.Delete(Original(file)));

            // 3. place the mods
            int failed = wanted.Count(w => !Try("replace", w.Key, () => Write(store, Target(w.Key), w.Value())));
            Logger.Write($"Mods: {wanted.Count - failed} file(s) in place, {restored.Count} put back, {failed} skipped");
        }
        state.AppliedModFiles.Clear(); // now in the list
        DeleteRemoved(settings.Mods);
    }

    private static Dictionary<string, Func<byte[]>> Wanted(Settings settings, List<string> families, Func<string, byte[]> original)
    {
        var wanted = new Dictionary<string, Func<byte[]>>(IgnoreCase);
        void AddFolder(string folder, IEnumerable<string> files)
        {
            foreach (var f in files) wanted[f] = () => File.ReadAllBytes(Path.Combine(folder, f));
        }
        foreach (var pack in settings.Mods.Packs.Where(p => p.Enabled)) AddFolder(ModPacks.Folder(pack), ModPacks.Files(pack));
        foreach (var (file, read) in ModPresets.Files(settings.Mods, families, original)) wanted[file] = read;
        if (!ModPresets.HasWideTopBar(settings) && EnginePresets.All.First(p => p.Id == "old-topbar").Current(settings.ActiveFastFlags) == 1) // only that bar still uses this picture
            foreach (var size in new[] { "", "@2x", "@3x" }) wanted[$@"content\textures\ui\TopBar\coloredlogo{size}.png"] = () => ModPresets.Asset($"logo-2021{size}.png");
        if (settings.ApplyModifications) AddFolder(Paths.Modifications, ModPacks.FilesIn(Paths.Modifications).Where(LooseAllowed));
        return wanted;
    }

    /// <summary>Flags have their own page, and programs are never replaced.</summary>
    private static bool LooseAllowed(string file)
    {
        var parts = file.Split('\\');
        return !Programs.Contains(Path.GetExtension(file)) && !parts.Contains("ClientSettings", IgnoreCase) && !parts.Contains(StoreName, IgnoreCase);
    }

    /// <summary>Up to 0.2 the list was in State.json and the originals in ModBackups.</summary>
    private static void TakeOver(string versionGuid, State state, Dictionary<string, bool> changed, Func<string, string> original)
    {
        foreach (var file in state.AppliedModFiles.Where(LooseAllowed))
        {
            var backup = Path.Combine(Paths.ModBackups, versionGuid, file);
            changed[file] = File.Exists(backup);
            if (!changed[file]) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(original(file))!);
            File.Copy(backup, original(file), true);
        }
    }

    /// <summary>Replaces a file in one step. Does nothing when it already has this content, so files open in Roblox are left alone.</summary>
    private static void Write(string store, string path, byte[] data)
    {
        var current = new FileInfo(path);
        if (current.Exists && current.Length == data.Length && File.ReadAllBytes(path).AsSpan().SequenceEqual(data)) return;
        Directory.CreateDirectory(store);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = Path.Combine(store, "writing.tmp");
        File.WriteAllBytes(temp, data);
        File.Move(temp, path, true);
    }

    private static bool Try(string what, string file, Action action)
    {
        try { action(); return true; }
        catch (Exception ex) { Logger.Write($"Could not {what} {file}: {ex.Message}"); return false; }
    }

    /// <summary>Deletes packs and files the user removed. Waits until here, so closing without saving loses nothing.</summary>
    private static void DeleteRemoved(ModSettings mods)
    {
        foreach (var name in mods.Removed.Where(n => mods.Packs.All(p => p.Id != n) && !mods.Presets.ContainsValue(n)))
            Try("delete", name, () =>
            {
                var folder = Path.Combine(Paths.ModPacks, name);
                if (ModSettings.IsPackId(name) && Directory.Exists(folder)) Directory.Delete(folder, true);
                else if (ModPresets.IsFile(name)) File.Delete(Path.Combine(Paths.PresetFiles, name));
            });
    }

    public static void WriteFastFlags(string versionGuid, JsonObject flags)
    {
        var dir = Path.Combine(RobloxDeployment.VersionDirectory(versionGuid), "ClientSettings");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "ClientAppSettings.json"),
            flags.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        Logger.Write($"Wrote {flags.Count} FastFlag(s)");
    }
}
