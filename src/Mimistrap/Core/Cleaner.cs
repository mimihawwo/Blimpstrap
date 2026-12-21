namespace Mimistrap.Core;

/// <summary>Deletes old cache and log files. Never touches mods, settings or installed versions.</summary>
public static class Cleaner
{
    public static List<FileInfo> Find(Settings s)
    {
        if (s.CleanerDays <= 0) return new();
        var limit = DateTime.Now.AddDays(-s.CleanerDays);
        var found = new List<FileInfo>();
        if (s.CleanDownloads) found.AddRange(Old(Paths.Downloads, "*", limit));
        if (s.CleanMimistrapLogs) found.AddRange(Old(Paths.Logs, "*.log", limit));
        if (s.CleanRobloxLogs) found.AddRange(Old(Paths.RobloxLogs, "*.log", limit));
        return found;
    }

    /// <param name="confirmed">Only these files, when the user has seen a list first.</param>
    public static (int files, long bytes) Run(Settings s, List<FileInfo>? confirmed = null)
    {
        int files = 0; long bytes = 0;
        foreach (var f in confirmed ?? Find(s))
        {
            try { f.Refresh(); if (!f.Exists) continue; var size = f.Length; f.Delete(); files++; bytes += size; }
            catch (Exception ex) { Logger.Write($"Cleaner skipped {f.Name}: {ex.Message}"); }
        }
        if (files > 0) Logger.Write($"Cleaner removed {files} file(s), {bytes / 1048576} MB");
        return (files, bytes);
    }

    private static IEnumerable<FileInfo> Old(string dir, string pattern, DateTime limit) =>
        Directory.Exists(dir) ? new DirectoryInfo(dir).GetFiles(pattern).Where(f => f.LastWriteTime < limit) : Array.Empty<FileInfo>();
}
