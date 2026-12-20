using System.Text.Json.Nodes;

namespace Mimistrap.Core;

/// <summary>
/// Overlays files from %LOCALAPPDATA%\Mimistrap\Modifications onto the Roblox install
/// (old textures, cursors, sounds...), backing up the originals so removed mods are reverted.
/// </summary>
public static class Modifications
{
    public static void Apply(string versionGuid, State state, bool enabled)
    {
        var versionDir = RobloxDeployment.VersionDirectory(versionGuid);
        var backupDir = Path.Combine(Paths.ModBackups, versionGuid);

        var wanted = enabled && Directory.Exists(Paths.Modifications)
            ? Directory.GetFiles(Paths.Modifications, "*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(Paths.Modifications, f))
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // revert mods that were removed
        foreach (var rel in state.AppliedModFiles.Where(r => !wanted.Contains(r)).ToList())
        {
            var target = Path.Combine(versionDir, rel);
            var backup = Path.Combine(backupDir, rel);
            try
            {
                if (File.Exists(backup)) File.Copy(backup, target, true);
                else if (File.Exists(target)) File.Delete(target);
                Logger.Write($"Reverted mod file {rel}");
            }
            catch (Exception ex) { Logger.Write(ex, $"Failed to revert {rel}"); }
        }

        foreach (var rel in wanted)
        {
            var source = Path.Combine(Paths.Modifications, rel);
            var target = Path.Combine(versionDir, rel);
            var backup = Path.Combine(backupDir, rel);

            if (!Path.GetFullPath(target).StartsWith(Path.GetFullPath(versionDir), StringComparison.OrdinalIgnoreCase))
                continue;

            if (File.Exists(target) && !File.Exists(backup) && !state.AppliedModFiles.Contains(rel, StringComparer.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
                File.Copy(target, backup);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target, true);
        }

        state.AppliedModFiles = wanted.ToList();
        if (wanted.Count > 0) Logger.Write($"Applied {wanted.Count} mod file(s)");
    }

    public static void WriteFastFlags(string versionGuid, JsonObject flags)
    {
        var dir = Path.Combine(RobloxDeployment.VersionDirectory(versionGuid), "ClientSettings");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "ClientAppSettings.json"),
            flags.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Logger.Write($"Wrote {flags.Count} FastFlag(s)");
    }
}
