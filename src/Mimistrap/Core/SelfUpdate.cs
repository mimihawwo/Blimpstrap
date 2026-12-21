using System.Diagnostics;

namespace Mimistrap.Core;

/// <summary>
/// Finds and downloads a newer Blimpstrap from its own GitHub page. The new program then asks to replace the installed one,
/// see <see cref="Views.UpdateWindow"/>.
/// </summary>
public static class SelfUpdate
{
    public const string Repo = "mimihawwo/Blimpstrap";
    private static string Folder => Path.Combine(Paths.Downloads, "Update");

    /// <summary>The newest release if it is newer than this program, otherwise null.</summary>
    public static async Task<ToolRelease?> CheckAsync(CancellationToken ct = default) =>
        await ToolDownload.LatestAsync(Repo, "^Blimpstrap\\.exe$", ct) is { } r && IsNewer(r.Version, Installation.Mine) ? r : null;

    /// <param name="tag">Such as v0.11.0.</param>
    public static bool IsNewer(string tag, Version mine) =>
        Version.TryParse(tag.TrimStart('v', 'V'), out var v) && new Version(v.Major, v.Minor, Math.Max(0, v.Build)) > new Version(mine.Major, mine.Minor, Math.Max(0, mine.Build));

    /// <summary>Downloads the release, checks it against GitHub's hash and starts it.</summary>
    public static async Task RunAsync(ToolRelease release, Action<double> progress, CancellationToken ct = default)
    {
        var file = Path.Combine(Folder, "Blimpstrap.exe");
        await ToolDownload.DownloadAsync(release, file, progress, ct);
        Logger.Write($"Starting the update to {release.Version}");
        Process.Start(new ProcessStartInfo(file) { UseShellExecute = false, WorkingDirectory = Folder })?.Dispose();
    }

    /// <summary>Deletes the downloaded program after an update. It is large, and the installed one is the same.</summary>
    public static void CleanUp()
    {
        if (!Installation.RunsInstalled || !Directory.Exists(Folder)) return;
        try { Directory.Delete(Folder, true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Logger.Write(ex, "The downloaded update stays until the next start"); }
    }
}
