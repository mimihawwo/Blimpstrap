using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Mimistrap.Core;

public record ClientVersion(string Version, string VersionGuid);

public record Package(string Name, string Md5, long PackedSize, long Size);

/// <summary>
/// Downloads and installs the Windows Roblox Player straight from Roblox's deployment CDN.
/// </summary>
public static class RobloxDeployment
{
    private const string BaseCdn = "https://setup.rbxcdn.com";

    /// <summary>Where each package is extracted to, relative to the version folder.</summary>
    private static readonly Dictionary<string, string> PackageDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RobloxApp.zip"] = "",
        ["redist.zip"] = "",
        ["shaders.zip"] = "shaders/",
        ["ssl.zip"] = "ssl/",
        ["WebView2.zip"] = "",
        ["WebView2RuntimeInstaller.zip"] = "WebView2RuntimeInstaller/",
        ["content-avatar.zip"] = "content/avatar/",
        ["content-configs.zip"] = "content/configs/",
        ["content-fonts.zip"] = "content/fonts/",
        ["content-sky.zip"] = "content/sky/",
        ["content-sounds.zip"] = "content/sounds/",
        ["content-textures2.zip"] = "content/textures/",
        ["content-models.zip"] = "content/models/",
        ["content-platform-fonts.zip"] = "PlatformContent/pc/fonts/",
        ["content-platform-dictionaries.zip"] = "PlatformContent/pc/shared_compression_dictionaries/",
        ["content-terrain.zip"] = "PlatformContent/pc/terrain/",
        ["content-textures3.zip"] = "PlatformContent/pc/textures/",
        ["extracontent-luapackages.zip"] = "ExtraContent/LuaPackages/",
        ["extracontent-translations.zip"] = "ExtraContent/translations/",
        ["extracontent-models.zip"] = "ExtraContent/models/",
        ["extracontent-textures.zip"] = "ExtraContent/textures/",
        ["extracontent-places.zip"] = "ExtraContent/places/",
    };

    private const string AppSettingsXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n" +
        "<Settings>\r\n" +
        "\t<ContentFolder>content</ContentFolder>\r\n" +
        "\t<BaseUrl>http://www.roblox.com</BaseUrl>\r\n" +
        "</Settings>\r\n";

    private static string ChannelBase(string channel) =>
        channel.Equals("LIVE", StringComparison.OrdinalIgnoreCase) ? BaseCdn : $"{BaseCdn}/channel/{channel.ToLowerInvariant()}";

    public static async Task<ClientVersion> GetLatestVersionAsync(string channel, CancellationToken ct = default)
    {
        var url = "https://clientsettingscdn.roblox.com/v2/client-version/WindowsPlayer";
        if (!channel.Equals("LIVE", StringComparison.OrdinalIgnoreCase))
            url += $"/channel/{channel}";

        using var doc = JsonDocument.Parse(await Http.Client.GetStringAsync(url, ct));
        var root = doc.RootElement;
        return new ClientVersion(
            root.GetProperty("version").GetString()!,
            root.GetProperty("clientVersionUpload").GetString()!);
    }

    public static async Task<List<Package>> GetPackagesAsync(string channel, string versionGuid, CancellationToken ct = default)
    {
        var text = await Http.Client.GetStringAsync($"{ChannelBase(channel)}/{versionGuid}-rbxPkgManifest.txt", ct);
        var lines = text.Split('\n').Select(l => l.Trim()).ToArray();
        if (lines.Length == 0 || lines[0] != "v0")
            throw new InvalidDataException($"Unknown package manifest format: '{lines.FirstOrDefault()}'");

        var packages = new List<Package>();
        for (int i = 1; i + 3 < lines.Length; i += 4)
        {
            if (string.IsNullOrEmpty(lines[i])) break;
            packages.Add(new Package(lines[i], lines[i + 1], long.Parse(lines[i + 2]), long.Parse(lines[i + 3])));
        }
        return packages;
    }

    public static string VersionDirectory(string versionGuid) => Path.Combine(Paths.Versions, versionGuid);

    public static bool IsInstalled(string versionGuid) =>
        File.Exists(Path.Combine(VersionDirectory(versionGuid), "RobloxPlayerBeta.exe"));

    /// <summary>Downloads and extracts every package. progress reports (bytesDone, bytesTotal).</summary>
    public static async Task InstallAsync(string channel, string versionGuid, IProgress<(long done, long total)>? progress, CancellationToken ct = default)
    {
        var packages = (await GetPackagesAsync(channel, versionGuid, ct))
            .Where(p => p.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var unknown in packages.Where(p => !PackageDirectories.ContainsKey(p.Name)))
            Logger.Write($"[WARN] Unknown package '{unknown.Name}', it will be skipped. The package map may need an update.");
        packages = packages.Where(p => PackageDirectories.ContainsKey(p.Name)).ToList();

        long total = packages.Sum(p => p.PackedSize);
        long done = 0;

        var target = VersionDirectory(versionGuid);
        var staging = target + ".partial";
        if (Directory.Exists(staging)) Directory.Delete(staging, true);
        Directory.CreateDirectory(staging);

        foreach (var pkg in packages)
        {
            ct.ThrowIfCancellationRequested();
            var zipPath = await DownloadPackageAsync(channel, versionGuid, pkg,
                new Progress<long>(b => progress?.Report((done + b, total))), ct);
            done += pkg.PackedSize;
            progress?.Report((done, total));

            var dest = Path.Combine(staging, PackageDirectories[pkg.Name]);
            Logger.Write($"Extracting {pkg.Name} -> {PackageDirectories[pkg.Name]}");
            ExtractSafely(zipPath, dest);
        }

        File.WriteAllText(Path.Combine(staging, "AppSettings.xml"), AppSettingsXml);

        if (Directory.Exists(target)) Directory.Delete(target, true);
        Directory.Move(staging, target);
        Logger.Write($"Installed {versionGuid}");
    }

    private static async Task<string> DownloadPackageAsync(string channel, string versionGuid, Package pkg, IProgress<long> progress, CancellationToken ct)
    {
        var cached = Path.Combine(Paths.Downloads, pkg.Md5);
        if (File.Exists(cached) && await Md5Async(cached, ct) == pkg.Md5)
        {
            Logger.Write($"Using cached {pkg.Name}");
            return cached;
        }

        var url = $"{ChannelBase(channel)}/{versionGuid}-{pkg.Name}";
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                Logger.Write($"Downloading {pkg.Name} (attempt {attempt})");
                using var response = await Http.Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
                response.EnsureSuccessStatusCode();

                var tmp = cached + ".tmp";
                await using (var src = await response.Content.ReadAsStreamAsync(ct))
                await using (var dst = File.Create(tmp))
                {
                    var buffer = new byte[81920];
                    long read = 0;
                    int n;
                    while ((n = await src.ReadAsync(buffer, ct)) > 0)
                    {
                        await dst.WriteAsync(buffer.AsMemory(0, n), ct);
                        read += n;
                        progress.Report(read);
                    }
                }

                var hash = await Md5Async(tmp, ct);
                if (hash != pkg.Md5)
                    throw new InvalidDataException($"Checksum mismatch for {pkg.Name}: expected {pkg.Md5}, got {hash}");

                File.Move(tmp, cached, true);
                return cached;
            }
            catch (Exception ex) when (attempt < 3 && ex is not OperationCanceledException)
            {
                Logger.Write(ex, $"Download of {pkg.Name} failed, retrying");
                await Task.Delay(1000 * attempt, ct);
            }
        }
    }

    private static void ExtractSafely(string zipPath, string destination)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination)) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(root);
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            // Roblox zips use backslashes and sometimes a leading "\" entry
            var name = entry.FullName.Replace('\\', '/').TrimStart('/');
            if (name.Length == 0) continue;

            var path = Path.GetFullPath(Path.Combine(root, name));
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Blocked path traversal entry: {entry.FullName}");

            if (name.EndsWith('/'))
            {
                Directory.CreateDirectory(path);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            entry.ExtractToFile(path, true);
        }
    }

    private static async Task<string> Md5Async(string file, CancellationToken ct)
    {
        await using var stream = File.OpenRead(file);
        return Convert.ToHexStringLower(await MD5.HashDataAsync(stream, ct));
    }

    /// <summary>Removes old version folders and unused download cache.</summary>
    public static void Cleanup(string keepVersionGuid)
    {
        foreach (var dir in Directory.GetDirectories(Paths.Versions))
        {
            if (Path.GetFileName(dir) == keepVersionGuid) continue;
            try
            {
                // Renaming fails while Roblox runs from this folder, so a live client is never half-deleted.
                var doomed = dir.EndsWith(".old") ? dir : dir + ".old";
                if (doomed != dir) Directory.Move(dir, doomed);
                Directory.Delete(doomed, true);
                Logger.Write($"Removed old version {Path.GetFileName(dir)}");
            }
            catch (Exception ex) { Logger.Write(ex, $"Could not remove {dir} (probably in use)"); }
        }
    }

    public static void CleanupDownloads(IEnumerable<Package> keep)
    {
        var keepSet = keep.Select(p => p.Md5).ToHashSet();
        foreach (var file in Directory.GetFiles(Paths.Downloads))
        {
            if (keepSet.Contains(Path.GetFileName(file))) continue;
            try { File.Delete(file); } catch { }
        }
    }
}
