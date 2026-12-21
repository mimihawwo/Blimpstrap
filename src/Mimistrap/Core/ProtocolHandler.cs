using Microsoft.Win32;

namespace Mimistrap.Core;

/// <summary>Registers Blimpstrap as the handler for roblox:// and roblox-player: links (per-user, no admin).</summary>
public static class ProtocolHandler
{
    private static readonly string[] Schemes = { "roblox", "roblox-player" };

    private static string? Command(string scheme)
    {
        using var key = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{scheme}\shell\open\command");
        return key?.GetValue("") as string;
    }

    private static bool IsOurs(string? command) => command is not null
        && (command.Contains(Paths.InstalledExe, StringComparison.OrdinalIgnoreCase) || command.Contains(Environment.ProcessPath!, StringComparison.OrdinalIgnoreCase));

    public static bool IsRegistered() => IsOurs(Command("roblox-player"));

    public static void Register()
    {
        // remembered, so uninstalling can hand the links back
        var state = State.Load();
        foreach (var scheme in Schemes)
            if (Command(scheme) is { Length: > 0 } old && !IsOurs(old)) state.PreviousLinks[scheme] = old;
        state.Save();
        foreach (var scheme in Schemes) Write(scheme, $"\"{Paths.Executable}\" \"%1\"", Paths.Executable);
        Logger.Write("Registered protocol handlers");
    }

    private static void Write(string scheme, string command, string exe)
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{scheme}");
        key.SetValue("", $"URL: {scheme} Protocol");
        key.SetValue("URL Protocol", "");
        using var icon = key.CreateSubKey("DefaultIcon");
        icon.SetValue("", $"\"{exe}\",0");
        using var cmd = key.CreateSubKey(@"shell\open\command");
        cmd.SetValue("", command);
    }

    /// <summary>Gives the links back to the launcher that had them, or to nobody if it is gone.</summary>
    public static void GiveBack()
    {
        var state = State.Load();
        foreach (var scheme in Schemes)
        {
            if (!IsOurs(Command(scheme))) continue;
            var old = state.PreviousLinks.GetValueOrDefault(scheme);
            if (Program(old) is { } exe && File.Exists(exe)) Write(scheme, old!, exe);
            else Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\{scheme}", false);
        }
    }

    /// <summary>The program in a command line such as "C:\a b\x.exe" -player "%1".</summary>
    public static string? Program(string? command)
    {
        command = command?.Trim();
        if (string.IsNullOrEmpty(command)) return null;
        return command[0] == '"' ? command[1..].Split('"')[0] : command.Split(' ')[0];
    }
}
