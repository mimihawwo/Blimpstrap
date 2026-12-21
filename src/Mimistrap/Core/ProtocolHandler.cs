using Microsoft.Win32;

namespace Mimistrap.Core;

/// <summary>Registers Blimpstrap as the handler for roblox:// and roblox-player: links (per-user, no admin).</summary>
public static class ProtocolHandler
{
    private static readonly string[] Schemes = { "roblox", "roblox-player" };

    public static bool IsRegistered()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\roblox-player\shell\open\command");
        return (key?.GetValue("") as string)?.Contains(Paths.Executable, StringComparison.OrdinalIgnoreCase) == true;
    }

    public static void Register()
    {
        foreach (var scheme in Schemes)
        {
            using var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{scheme}");
            key.SetValue("", $"URL: {scheme} Protocol");
            key.SetValue("URL Protocol", "");
            using var icon = key.CreateSubKey("DefaultIcon");
            icon.SetValue("", $"\"{Paths.Executable}\",0");
            using var cmd = key.CreateSubKey(@"shell\open\command");
            cmd.SetValue("", $"\"{Paths.Executable}\" \"%1\"");
        }
        Logger.Write("Registered protocol handlers");
    }
}
