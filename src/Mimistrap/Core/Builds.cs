using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Mimistrap.Core;

/// <param name="Id">Roblox's name for it, such as version-c1f9d027352b4852.</param>
/// <param name="Version">Such as 0.751.0.7511602.</param>
public record RobloxBuild(string Id, string Version, DateTime? Date);

/// <summary>
/// Which Roblox builds exist. Only names come from the lists: every file is downloaded from Roblox itself, with its checksums.
/// </summary>
public static partial class Builds
{
    public const string ArchiveRepo = "meowlyyy/RobloxVersionArchive";
    private const string HistoryUrl = "https://setup.rbxcdn.com/DeployHistory.txt";
    private const string ArchiveUrl = $"https://raw.githubusercontent.com/{ArchiveRepo}/main/Global/WindowsPlayer/LIVE/DeployHistory.json";
    /// <summary>Roblox deleted everything older (checked in December 2026).</summary>
    private static readonly DateTime Oldest = new(2024, 4, 16);

    private static string CacheFile => Path.Combine(Paths.Base, "Builds.json");

    public static bool IsId(string? id) => id is not null && WholeId().IsMatch(id);

    /// <summary>The build named anywhere in a text, for example in a link from a download site.</summary>
    public static string? FindId(string text) => AnyId().Match(text) is { Success: true } m ? m.Value.ToLowerInvariant() : null;

    /// <summary>Every known build, newest first. Falls back to the last list when both sources fail.</summary>
    public static async Task<List<RobloxBuild>> LoadAsync(CancellationToken ct = default)
    {
        async Task<string?> Get(string url)
        {
            try { return await Http.Client.GetStringAsync(url, ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested) { Logger.Write(ex, "A list of Roblox builds can't be read"); return null; }
        }
        var (history, archive) = (Get(HistoryUrl), Get(ArchiveUrl));
        await Task.WhenAll(history, archive);
        if (history.Result is null && archive.Result is null)
            return Cached() is { Count: > 0 } old ? old : throw new InvalidOperationException("The list of Roblox builds can't be reached. Check your connection and try again.");
        var all = Merge(history.Result ?? "", archive.Result ?? "{}", Cached());
        try { File.WriteAllText(CacheFile, JsonSerializer.Serialize(all)); } catch (Exception ex) { Logger.Write(ex, "The list of builds can't be kept"); }
        return all;
    }

    public static List<RobloxBuild> Cached()
    {
        try { return File.Exists(CacheFile) ? JsonSerializer.Deserialize<List<RobloxBuild>>(File.ReadAllText(CacheFile))!.Where(b => IsId(b?.Id) && b!.Version is not null).ToList() : []; }
        catch (Exception ex) { Logger.Write(ex, "The kept list of builds is damaged"); return []; }
    }

    /// <summary>Roblox's own history has the dates, but hides the names since March 2026. The archive has the names, but no dates.</summary>
    public static List<RobloxBuild> Merge(string history, string archive, IEnumerable<RobloxBuild> known)
    {
        var dates = new Dictionary<string, DateTime>(); // version number -> first release
        var found = new Dictionary<string, RobloxBuild>();
        foreach (Match m in HistoryLine().Matches(history))
        {
            if (!DateTime.TryParse(m.Groups[2].Value, CultureInfo.InvariantCulture, out var date)) continue;
            var version = string.Join('.', m.Groups[3].Value.Split(',', StringSplitOptions.TrimEntries));
            dates.TryAdd(version, date);
            if (IsId(m.Groups[1].Value)) found.TryAdd(m.Groups[1].Value, new(m.Groups[1].Value, version, date));
        }
        try
        {
            using var doc = JsonDocument.Parse(archive);
            foreach (var e in doc.RootElement.EnumerateObject())
            {
                var id = e.Value.GetProperty("clientVersion").GetString();
                var version = string.Join('.', new[] { "majorRev", "version", "patch", "changeList" }.Select(n => e.Value.GetProperty(n).GetInt64()));
                if (IsId(id)) found.TryAdd(id!, new(id!, version, dates.TryGetValue(version, out var d) ? d : null));
            }
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { Logger.Write(ex, "The archive of builds has an unknown format"); }
        foreach (var b in known) found.TryAdd(b.Id, b);
        return found.Values
            .Where(b => b.Date is { } d ? d >= Oldest : Number(b.Version) >= new Version(0, 621))
            .OrderByDescending(b => Number(b.Version)).ThenByDescending(b => b.Date).ToList();
    }

    public static Version Number(string version) => System.Version.TryParse(version, out var v) ? v : new Version();

    /// <summary>False when Roblox has deleted the build. A failing connection is an exception instead.</summary>
    public static async Task<bool> ExistsAsync(string id, CancellationToken ct = default)
    {
        using var ask = new HttpRequestMessage(HttpMethod.Head, $"https://setup.rbxcdn.com/{id}-rbxPkgManifest.txt");
        using var answer = await Http.Client.SendAsync(ask, ct);
        if (answer.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound) return false;
        answer.EnsureSuccessStatusCode();
        return true;
    }

    /// <summary>The builds on this PC that Blimpstrap installed, newest first.</summary>
    public static List<RobloxBuild> Installed()
    {
        if (!Directory.Exists(Paths.Versions)) return [];
        var dates = Cached().ToDictionary(b => b.Id, b => b.Date);
        return Directory.GetDirectories(Paths.Versions).Select(d => Path.GetFileName(d))
            .Where(id => IsId(id) && RobloxDeployment.IsInstalled(id) && RobloxDeployment.IsOwn(RobloxDeployment.VersionDirectory(id)))
            .Select(id => new RobloxBuild(id, InstalledNumber(id) ?? "", dates.GetValueOrDefault(id)))
            .OrderByDescending(b => Number(b.Version)).ToList();
    }

    private static string? InstalledNumber(string id)
    {
        var exe = Path.Combine(RobloxDeployment.VersionDirectory(id), "RobloxPlayerBeta.exe");
        if (!File.Exists(exe) || FileVersionInfo.GetVersionInfo(exe).FileVersion is not { Length: > 0 } v) return null;
        return v.Replace(" ", "").Replace(',', '.'); // it is written as "0, 751, 0, 7511602"
    }

    /// <summary>The version number of a build, or its name when the number isn't known.</summary>
    public static string NumberOf(string id) => InstalledNumber(id) ?? Cached().Find(b => b.Id == id)?.Version ?? id;

    [GeneratedRegex("^version-[0-9a-f]{16}$")] private static partial Regex WholeId();
    [GeneratedRegex("version-[0-9a-f]{16}(?![0-9a-f])", RegexOptions.IgnoreCase)] private static partial Regex AnyId();
    [GeneratedRegex(@"New WindowsPlayer (version-\w+) at ([^\r\n]*?), file version: (\d+, \d+, \d+, \d+)")] private static partial Regex HistoryLine();
}
