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
    /// The folder for the program and Roblox when the user picks <paramref name="root"/>: exactly that folder, whatever else is in it.
    /// Only something installed by an older version stays where it is, because that one made a folder in between.
    /// </summary>
    public static string HomeIn(string? root)
    {
        if (string.IsNullOrWhiteSpace(root)) return Base;
        if (File.Exists(Path.Combine(root, "Versions", VersionsMark))) return root;
        foreach (var name in new[] { "Blimpstrap", "Mimistrap" }) // up to 0.8.0, and its name up to 0.6
            if (Path.Combine(root, name) is var old && (File.Exists(Path.Combine(old, "Versions", VersionsMark)) || File.Exists(Path.Combine(old, "App", "Blimpstrap.exe")))) return old;
        return root;
    }

    /// <summary>The lock file. It stays in the Versions folder and shows that Blimpstrap uses it.</summary>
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
