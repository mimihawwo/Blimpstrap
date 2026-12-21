namespace Mimistrap.Core;

public static class Paths
{
    public static string Base { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mimistrap");

    /// <summary>User-chosen parent folder for Roblox, or null for the default.</summary>
    public static string? RobloxRoot { get; set; }

    // Always a Mimistrap-owned subfolder, so another launcher's files in the same place are never touched.
    public static string Versions => string.IsNullOrWhiteSpace(RobloxRoot)
        ? Path.Combine(Base, "Versions")
        : Path.Combine(RobloxRoot, "Mimistrap", "Versions");
    public static string ModPacks => Path.Combine(Base, "ModPacks");
    public static string PresetFiles => Path.Combine(Base, "PresetFiles");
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

    public static string Executable => Environment.ProcessPath!;

    public static void EnsureCreated()
    {
        foreach (var dir in new[] { Base, Versions, Downloads, Modifications, ModPacks, PresetFiles, ModBackups, Icons, Logs })
            Directory.CreateDirectory(dir);
    }
}
