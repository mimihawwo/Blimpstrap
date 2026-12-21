namespace Mimistrap.Core;

public static class Paths
{
    /// <summary>Settable so tests never touch the real data.</summary>
    public static string Base { get; set; } = DefaultBase();

    private static string DefaultBase()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var before = Path.Combine(local, "Mimistrap"); // its name up to 0.6
        return Directory.Exists(before) ? before : Path.Combine(local, "Blimpstrap");
    }

    /// <summary>User-chosen parent folder for Roblox, or null for the default.</summary>
    public static string? RobloxRoot { get; set; }

    public static string Versions => Path.Combine(HomeIn(RobloxRoot), "Versions");
    /// <summary>
    /// The folder for the program and Roblox when the user picks <paramref name="root"/>: that folder itself. Only when it already
    /// holds another launcher's files, or is a whole drive, does Blimpstrap make a folder of its own in it.
    /// </summary>
    public static string HomeIn(string? root)
    {
        if (string.IsNullOrWhiteSpace(root)) return Base;
        if (Path.GetFileName(Path.TrimEndingDirectorySeparator(root)).Equals("Blimpstrap", StringComparison.OrdinalIgnoreCase)) return root;
        // up to 0.8.0 there was always a folder in between; an installation that has one stays where it is
        string own = Path.Combine(root, "Blimpstrap"), before = Path.Combine(root, "Mimistrap"); // its name up to 0.6
        if (File.Exists(Path.Combine(own, "App", "Blimpstrap.exe")) || Directory.Exists(Path.Combine(own, "Versions"))) return own;
        if (Directory.Exists(Path.Combine(before, "Versions"))) return before;
        return Path.GetPathRoot(root) == root || UsedByOthers(root) ? own : root;
    }

    /// <summary>Whether another program keeps files in the places Blimpstrap would use in this folder.</summary>
    public static bool UsedByOthers(string root)
    {
        static bool Foreign(string folder, string ours) => Directory.Exists(folder) && !File.Exists(Path.Combine(folder, ours))
            && Directory.EnumerateFileSystemEntries(folder).Any();
        try { return Foreign(Path.Combine(root, "Versions"), VersionsMark) || Foreign(Path.Combine(root, "App"), "Blimpstrap.exe"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; }
    }

    /// <summary>The lock file. It stays in the Versions folder and shows that the folder is ours.</summary>
    public const string VersionsMark = ".lock";

    /// <summary>Whether Blimpstrap made this folder itself, so it may go when it is empty. A folder the user picked stays.</summary>
    public static bool IsOwnFolder(string folder) => Same(folder, Base)
        || Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)) is var n && (n.Equals("Blimpstrap", StringComparison.OrdinalIgnoreCase) || n.Equals("Mimistrap", StringComparison.OrdinalIgnoreCase));

    public static string ModPacks => Path.Combine(Base, "ModPacks");
    public static string PresetFiles => Path.Combine(Base, "PresetFiles");
    /// <summary>Companion programs: Fleasion and the shader overlay.</summary>
    public static string Tools => Path.Combine(Base, "Tools");
    public static string Icons => Path.Combine(Base, "Icons");
    public static string HistoryFile => Path.Combine(Base, "History.json");
    public static string Downloads => Path.Combine(Base, "Downloads");
    public static string Modifications => Path.Combine(Base, "Modifications");
    public static string ModBackups => Path.Combine(Base, "ModBackups");
    public static string Logs => Path.Combine(Base, "Logs");
    public static string SettingsFile => Path.Combine(Base, "Settings.json");
    public static string StateFile => Path.Combine(Base, "State.json");

    public static string RobloxLogs => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "logs");

    /// <summary>The installed program. See <see cref="Installation"/>.</summary>
    public static string App => AppFolder ?? Path.Combine(Base, "App");
    /// <summary>Where the program is installed, when that is not the default place. Kept in <see cref="State"/>.</summary>
    public static string? AppFolder { get; set; }
    /// <summary>Where the program belongs with the current choice of folder.</summary>
    public static string AppTarget => Path.Combine(HomeIn(RobloxRoot), "App");
    public static string InstalledExe => Path.Combine(App, "Blimpstrap.exe");
    /// <summary>What shortcuts and links should open: the installed program, or this one while it isn't installed.</summary>
    public static string Executable => File.Exists(InstalledExe) ? InstalledExe : Environment.ProcessPath!;

    public static bool Same(string? a, string? b) => !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b)
        && string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

    public static void EnsureCreated()
    {
        // not Versions: the chosen drive may be missing, and that must not block saving a new choice
        foreach (var dir in new[] { Base, Downloads, Modifications, ModPacks, PresetFiles, ModBackups, Icons, Logs })
            Directory.CreateDirectory(dir);
    }
}
