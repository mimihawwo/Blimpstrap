namespace Mimistrap.Core;

public static class Paths
{
    public static string Base { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mimistrap");

    public static string Versions => Path.Combine(Base, "Versions");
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
        foreach (var dir in new[] { Base, Versions, Downloads, Modifications, ModBackups, Logs })
            Directory.CreateDirectory(dir);
    }
}
