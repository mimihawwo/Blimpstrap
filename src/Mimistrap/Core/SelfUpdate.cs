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
    /// <summary>First argument of a downloaded program that replaces the installed one without asking: tag, process to wait for, what to start then.</summary>
    public const string FinishArgument = "--finish-update";
    /// <summary>Second argument of a launch that comes from an update, so a failed one can't start over and over.</summary>
    public const string SkipArgument = "--no-update";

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

    /// <summary>
    /// Looks for a newer version before Roblox starts, and downloads it. True when the new program has taken over: this one then
    /// has to close, and Roblox starts from the updated one. Nothing here may keep somebody from playing.
    /// </summary>
    /// <param name="launch">The Roblox link, or -player.</param>
    public static async Task<bool> BeforeLaunchAsync(Settings settings, string launch, Action<string> status, Action<double?> progress, CancellationToken ct)
    {
        // while another window is open its files can't be replaced, and a running game still needs its launcher
        if (settings.Updates != "Auto" || !Installation.RunsInstalled || OthersOpen() || Process.GetProcessesByName("RobloxPlayerBeta").Length > 0) return false;
        try
        {
            ToolRelease? release;
            using (var soon = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                soon.CancelAfter(TimeSpan.FromSeconds(4));
                release = await CheckAsync(soon.Token);
            }
            if (release is null || release.Version == State.Load().FailedUpdate) return false;
            status($"Updating Blimpstrap to {release.Version.TrimStart('v')}...");
            var file = Path.Combine(Folder, "Blimpstrap.exe");
            await ToolDownload.DownloadAsync(release, file, p => progress(p), ct);
            ct.ThrowIfCancellationRequested();
            var start = new ProcessStartInfo(file) { UseShellExecute = false, WorkingDirectory = Folder };
            foreach (var a in new[] { FinishArgument, release.Version, Environment.ProcessId.ToString(), launch }) start.ArgumentList.Add(a);
            using var next = Process.Start(start);
            Logger.Write($"Updating to {release.Version} before the launch");
            return next is not null;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            Logger.Write(ex, "No update before this launch");
            progress(null);
            return false;
        }
    }

    private static bool OthersOpen()
    {
        var all = Process.GetProcessesByName("Blimpstrap");
        try { return all.Length > 1; }
        finally { foreach (var p in all) p.Dispose(); }
    }

    /// <summary>The other half, in the downloaded program: waits for the old one to close, replaces it, and starts Roblox through the installed one.</summary>
    /// <param name="install">Replaced in tests.</param>
    public static async Task FinishAsync(string tag, int oldProcess, string launch, Action? install = null, Action<string[]>? start = null)
    {
        install ??= () => Installation.Install();
        start ??= args =>
        {
            var info = new ProcessStartInfo(Paths.InstalledExe) { UseShellExecute = false };
            foreach (var a in args) info.ArgumentList.Add(a);
            Process.Start(info)?.Dispose();
        };
        try
        {
            try
            {
                using var old = Process.GetProcessById(oldProcess);
                using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                await old.WaitForExitAsync(wait.Token);
            }
            catch (ArgumentException) { } // it is closed already
            for (int attempt = 1; ; attempt++)
                try { install(); break; }
                catch (IOException) when (attempt < 5) { await Task.Delay(500); } // virus scanners hold a file for a moment
            Logger.Write($"Updated to {tag}");
        }
        catch (Exception ex)
        {
            Logger.Write(ex, "The update could not be installed, Roblox starts with the old version");
            var state = State.Load();
            state.FailedUpdate = tag;
            state.Save();
        }
        start([launch, SkipArgument]);
    }

    /// <summary>Deletes the downloaded program after an update. It is large, and the installed one is the same.</summary>
    public static void CleanUp()
    {
        if (!Installation.RunsInstalled || !Directory.Exists(Folder)) return;
        try { Directory.Delete(Folder, true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Logger.Write(ex, "The downloaded update stays until the next start"); }
    }
}
