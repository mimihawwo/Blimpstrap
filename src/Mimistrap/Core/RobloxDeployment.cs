using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Mimistrap.Core;

public record ClientVersion(string Version, string VersionGuid);

public record Package(string Name, string Md5, long PackedSize, long Size);

/// <summary>
/// Downloads and installs the Windows Roblox Player straight from Roblox's deployment CDN.
/// </summary>
public static partial class RobloxDeployment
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

    /// <summary>
    /// One install, repair or cleanup at a time across all Blimpstrap processes.
    /// A locked file, unlike a mutex, can be released from any thread and disappears if the process crashes.
    /// </summary>
    public static async Task<IDisposable> LockAsync(CancellationToken ct)
    {
        while (true)
        {
            if (TryLock() is { } l) return l;
            await Task.Delay(300, ct);
        }
    }

    private static FileStream? TryLock()
    {
        Directory.CreateDirectory(Paths.Versions);
        try { return new FileStream(Path.Combine(Paths.Versions, Paths.VersionsMark), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return null; }
    }

    /// <summary>True when a running client uses this folder, or when that can't be ruled out.</summary>
    public static bool InUse(string dir)
    {
        var prefix = Path.GetFullPath(dir) + Path.DirectorySeparatorChar;
        foreach (var p in System.Diagnostics.Process.GetProcessesByName("RobloxPlayerBeta"))
            using (p)
            {
                string? path;
                try { path = p.MainModule?.FileName; } catch { path = null; }
                if (path is null || path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
            }
        return false;
    }

    /// <summary>Downloads and extracts every package. progress reports (bytesDone, bytesTotal). Call with the lock held.</summary>
    public static async Task InstallAsync(string channel, string versionGuid, Action<long, long>? progress, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Paths.Downloads);
        if (Directory.Exists(VersionDirectory(versionGuid)) && InUse(VersionDirectory(versionGuid)))
            throw new InvalidOperationException("Roblox is running from the folder that needs to be replaced. Close Roblox and try again.");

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
        Mark(staging);
        if (File.Exists(Path.Combine(target, KeepMark))) File.WriteAllText(Path.Combine(staging, KeepMark), "");

        foreach (var pkg in packages)
        {
            ct.ThrowIfCancellationRequested();
            var zipPath = await DownloadPackageAsync(channel, versionGuid, pkg,
                b => progress?.Invoke(done + b, total), ct);
            done += pkg.PackedSize;
            progress?.Invoke(done, total);

            var dest = Path.Combine(staging, PackageDirectories[pkg.Name]);
            Logger.Write($"Extracting {pkg.Name} -> {PackageDirectories[pkg.Name]}");
            ExtractSafely(zipPath, dest, ct);
        }

        File.WriteAllText(Path.Combine(staging, "AppSettings.xml"), AppSettingsXml);

        ct.ThrowIfCancellationRequested();
        Swap(staging, target);
        Logger.Write($"Installed {versionGuid}");
    }

    /// <summary>Puts staging in place of target. The old folder comes back if anything fails.</summary>
    public static void Swap(string staging, string target)
    {
        var old = target + ".old";
        if (Directory.Exists(old)) Directory.Delete(old, true);
        var replaced = Directory.Exists(target);
        if (replaced) Directory.Move(target, old); // fails as a whole while a file inside is open
        try { Directory.Move(staging, target); }
        catch { if (replaced) Directory.Move(old, target); throw; }
        if (!replaced) return;
        try { Directory.Delete(old, true); } catch (Exception ex) { Logger.Write(ex, "The replaced version is removed later"); }
    }

    private static async Task<string> DownloadPackageAsync(string channel, string versionGuid, Package pkg, Action<long> progress, CancellationToken ct)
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
                        progress(read);
                    }
                }

                var hash = await Md5Async(tmp, ct);
                if (hash != pkg.Md5)
                    throw new InvalidDataException($"Checksum mismatch for {pkg.Name}: expected {pkg.Md5}, got {hash}");

                File.Move(tmp, cached, true);
                return cached;
            }
            catch (Exception ex) when (attempt < 3 && !ct.IsCancellationRequested)
            {
                Logger.Write(ex, $"Download of {pkg.Name} failed, retrying");
                await Task.Delay(1000 * attempt, ct);
            }
        }
    }

    private static void ExtractSafely(string zipPath, string destination, CancellationToken ct)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination)) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(root);
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            ct.ThrowIfCancellationRequested();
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

    [System.Text.RegularExpressions.GeneratedRegex(@"^version-[0-9a-f]{16}(\.partial)?(\.old)?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex OwnFolder();

    private const string OwnMark = ".blimpstrap";
    /// <summary>Remembers inside a version folder that Blimpstrap installed it.</summary>
    public static void Mark(string version) => File.WriteAllText(Path.Combine(version, OwnMark), "Installed by Blimpstrap");

    /// <summary>Another launcher may keep its Roblox in the same folder under the same kind of name, so only ours may be deleted.</summary>
    public static bool IsOwn(string dir) => OwnFolder().Match(Path.GetFileName(dir)) is { Success: true } m
        && (m.Groups[1].Success || m.Groups[2].Success || File.Exists(Path.Combine(dir, OwnMark)));

    private const string KeepMark = ".keep";
    /// <summary>Picked by hand under Roblox versions, so it stays until the user removes it.</summary>
    public static void Keep(string versionGuid) => File.WriteAllText(Path.Combine(VersionDirectory(versionGuid), KeepMark), "");

    /// <summary>Deletes one version, if Blimpstrap installed it. Call with the lock held.</summary>
    public static void Remove(string versionGuid)
    {
        var dir = VersionDirectory(versionGuid);
        if (!Directory.Exists(dir) || !IsOwn(dir)) return;
        if (InUse(dir)) throw new InvalidOperationException("Roblox is running from this version. Close Roblox and try again.");
        var doomed = dir + ".old";
        if (Directory.Exists(doomed)) Directory.Delete(doomed, true);
        Directory.Move(dir, doomed); // fails as a whole while a file inside is open
        Directory.Delete(doomed, true);
    }

    /// <summary>Up to 0.9.0 the versions had no mark. Back then nothing else could be in the folder, so all of them are ours.</summary>
    public static void MarkOlderInstalls()
    {
        var state = State.Load();
        if (state.VersionsMarked || state.InstalledVersionGuid is null || !File.Exists(Path.Combine(Paths.Versions, Paths.VersionsMark))) return;
        try
        {
            foreach (var dir in Directory.GetDirectories(Paths.Versions)) if (OwnFolder().IsMatch(Path.GetFileName(dir))) Mark(dir);
            state.VersionsMarked = true;
            state.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Logger.Write(ex, "The Roblox versions could not be marked yet"); }
    }

    /// <summary>Removes every Roblox version Blimpstrap put into the folder, and the folder itself unless something else is in it.</summary>
    public static void RemoveAll(string versions)
    {
        if (!Directory.Exists(versions)) return;
        foreach (var dir in Directory.GetDirectories(versions))
            if (IsOwn(dir)) Directory.Delete(dir, true);
        File.Delete(Path.Combine(versions, Paths.VersionsMark));
        if (!Directory.EnumerateFileSystemEntries(versions).Any()) Directory.Delete(versions);
    }

    /// <summary>
    /// Removes old versions and leftovers. Skips anything Blimpstrap didn't install itself and everything picked by hand,
    /// and does nothing during an install.
    /// </summary>
    public static void Cleanup(params string?[] keep)
    {
        if (!Directory.Exists(Paths.Versions)) return;
        using var held = TryLock();
        if (held is null) return;
        foreach (var dir in Directory.GetDirectories(Paths.Versions))
        {
            var name = Path.GetFileName(dir);
            if (keep.Contains(name) || !IsOwn(dir) || !name.Contains('.') && File.Exists(Path.Combine(dir, KeepMark)) || InUse(dir)) continue;
            try
            {
                // Renaming fails while any file inside is open, so a live client is never half-deleted.
                var doomed = dir.EndsWith(".old", StringComparison.OrdinalIgnoreCase) ? dir : dir + ".old";
                if (doomed != dir)
                {
                    if (Directory.Exists(doomed)) Directory.Delete(doomed, true);
                    Directory.Move(dir, doomed);
                }
                Directory.Delete(doomed, true);
                Logger.Write($"Removed old version {name}");
            }
            catch (Exception ex) { Logger.Write($"Could not remove {name} yet: {ex.Message}"); }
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
