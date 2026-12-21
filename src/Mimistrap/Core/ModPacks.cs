using System.IO.Compression;
using System.Text.RegularExpressions;

namespace Mimistrap.Core;

public class ModPack
{
    /// <summary>Also the folder name inside <see cref="Paths.ModPacks"/>.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

/// <summary>A file that several enabled packs contain. The last pack is the one that is used.</summary>
public record ModConflict(string File, List<ModPack> Packs);

/// <summary>Imports mod packs from ZIP files or folders. Each pack is stored as content\, ExtraContent\ and PlatformContent\.</summary>
public static partial class ModPacks
{
    public const int MaxFiles = 10_000;
    public const long MaxBytes = 512L << 20;

    private static readonly StringComparer IgnoreCase = StringComparer.OrdinalIgnoreCase;
    private static readonly HashSet<string> Roots = new(IgnoreCase) { "content", "ExtraContent", "PlatformContent" };
    private static readonly HashSet<string> AssetTypes = new(IgnoreCase)
        { ".png", ".jpg", ".jpeg", ".dds", ".tex", ".mesh", ".ogg", ".mp3", ".wav", ".ttf", ".otf", ".ttc" };

    private record Item(string Name, long Size, Func<Stream> Open);

    public static string Folder(ModPack pack) => Path.Combine(Paths.ModPacks, pack.Id);

    public static ModPack Import(string path)
    {
        if (Directory.Exists(path)) return Import(FolderItems(new DirectoryInfo(path)), new DirectoryInfo(path).Name);
        using var zip = ZipFile.OpenRead(path);
        return Import(ZipItems(zip), Path.GetFileNameWithoutExtension(path));
    }

    private static ModPack Import(IEnumerable<Item> items, string name)
    {
        // everything is checked before the first file is written
        var files = FindAssets(items);
        if (files.Sum(f => f.Value.Size) > MaxBytes) throw TooBig();

        var pack = new ModPack { Name = name };
        var target = Folder(pack);
        var staging = target + ".partial";
        try
        {
            long left = MaxBytes;
            foreach (var (relative, item) in files)
            {
                var file = Path.Combine(staging, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                using var from = item.Open();
                using var to = new FileStream(file, FileMode.CreateNew);
                CopyLimited(from, to, ref left);
            }
            Directory.Move(staging, target);
        }
        catch
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            throw;
        }
        Logger.Write($"Imported a mod pack with {files.Count} file(s)");
        return pack;
    }

    /// <summary>Asset files by their path inside the Roblox folder, wherever that folder is inside the pack.</summary>
    private static Dictionary<string, Item> FindAssets(IEnumerable<Item> items)
    {
        var found = new List<(string Prefix, int Depth, string Relative, Item Item)>();
        int count = 0;
        foreach (var item in items)
        {
            if (++count > MaxFiles) throw new InvalidDataException($"This pack has more than {MaxFiles} files.");
            var parts = SafeParts(item.Name);
            int root = Array.FindIndex(parts, Roots.Contains);
            if (root < 0 || parts[0] == "__MACOSX") continue;
            var relative = string.Join('\\', parts[root..]);
            if (IsAsset(relative)) found.Add((string.Join('\\', parts[..root]), root, relative, item));
        }
        if (found.Count == 0)
            throw new InvalidDataException("No Roblox mod files were found. A pack needs a folder named content, ExtraContent or PlatformContent.");

        int depth = found.Min(f => f.Depth);
        var top = found.Where(f => f.Depth == depth).GroupBy(f => f.Prefix, IgnoreCase).ToList();
        if (top.Count > 1)
            throw new InvalidDataException($"This contains several mods ({string.Join(", ", top.Take(4).Select(g => g.Key))}). Unpack it and add the ones you want as folders.");

        var files = new Dictionary<string, Item>(IgnoreCase);
        foreach (var f in top[0])
            if (!files.TryAdd(f.Relative, f.Item)) throw new InvalidDataException($"The file {f.Relative} is in this pack twice.");
        return files;
    }

    private static IEnumerable<Item> ZipItems(ZipArchive zip)
    {
        foreach (var e in zip.Entries)
        {
            bool unixLink = (e.ExternalAttributes >> 16 & 0xF000) == 0xA000;
            if (unixLink || ((FileAttributes)e.ExternalAttributes).HasFlag(FileAttributes.ReparsePoint)) throw HasLink(e.FullName);
            yield return new Item(e.FullName, e.Length, e.Open);
        }
    }

    private static IEnumerable<Item> FolderItems(DirectoryInfo top)
    {
        var folders = new Stack<DirectoryInfo>([top]);
        while (folders.TryPop(out var folder))
            foreach (var info in folder.EnumerateFileSystemInfos())
            {
                if (info.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw HasLink(info.Name);
                if (info is DirectoryInfo sub) folders.Push(sub);
                // starts with the chosen folder's own name, so picking "content" itself works too
                else if (info is FileInfo f) yield return new Item(Path.Combine(top.Name, Path.GetRelativePath(top.FullName, f.FullName)), f.Length, f.OpenRead);
            }
    }

    /// <summary>Splits a path from a pack and refuses anything that could end up outside its folder.</summary>
    private static string[] SafeParts(string name)
    {
        var parts = name.Replace('/', '\\').Split('\\');
        if (parts.Length > 1 && parts[^1].Length == 0) parts = parts[..^1]; // folder entry
        if (parts.Length > 1 && parts[0] == ".") parts = parts[1..];
        if (name.Length > 400 || parts.Any(p => p.Length == 0 || p.EndsWith('.') || p.EndsWith(' ')
                                               || p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || DeviceName().IsMatch(p)))
            throw new InvalidDataException($"This pack was refused because it contains an unsafe path: {name}");
        return parts;
    }

    [GeneratedRegex(@"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(COM|LPT)[0-9¹²³]) *(\.|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DeviceName();

    private static bool IsAsset(string relative)
    {
        var parts = relative.Split('\\');
        if (!Roots.Contains(parts[0]) || parts.Contains("ClientSettings", IgnoreCase) || parts[^1].StartsWith("._")) return false;
        return AssetTypes.Contains(Path.GetExtension(relative))
            || relative.StartsWith(ModPresets.FontFamilies + "\\", StringComparison.OrdinalIgnoreCase) && relative.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
    }

    private static void CopyLimited(Stream from, Stream to, ref long left)
    {
        var buffer = new byte[81920];
        int n;
        while ((n = from.Read(buffer)) > 0)
        {
            if ((left -= n) < 0) throw TooBig(); // a ZIP can lie about its size
            to.Write(buffer, 0, n);
        }
    }

    private static InvalidDataException TooBig() => new($"This pack is larger than {MaxBytes >> 20} MB.");
    private static InvalidDataException HasLink(string name) => new($"This pack was refused because it contains a link: {name}");

    /// <summary>Paths of a stored pack, relative to the Roblox folder. Checked again, because the user can edit the folder.</summary>
    public static List<string> Files(ModPack pack) => FilesIn(Folder(pack)).Where(IsAsset).ToList();

    internal static IEnumerable<string> FilesIn(string folder) => !Directory.Exists(folder) ? [] :
        Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint })
            .Select(f => Path.GetRelativePath(folder, f));

    public static List<ModConflict> Conflicts(ModSettings mods) => mods.Packs.Where(p => p.Enabled)
        .SelectMany(p => Files(p).Select(f => (File: f, Pack: p)))
        .GroupBy(x => x.File, x => x.Pack, IgnoreCase)
        .Where(g => g.Count() > 1)
        .Select(g => new ModConflict(g.Key, g.ToList())).ToList();
}
