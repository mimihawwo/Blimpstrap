namespace Mimistrap.Core;

/// <summary>Creates .lnk files. Nothing is created without the user pressing a button.</summary>
public static class Shortcuts
{
    public static string Desktop => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    public static string StartMenu => Environment.GetFolderPath(Environment.SpecialFolder.Programs);

    public static string Create(string folder, string name, string arguments, string iconFile)
    {
        var safe = string.Concat(name.Trim().Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).TrimEnd('.', ' ');
        if (safe.Length == 0) throw new ArgumentException("The shortcut needs a name.");
        var path = Path.Combine(folder, safe + ".lnk");

        var type = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("Windows Script Host is not available.");
        dynamic shell = Activator.CreateInstance(type)!;
        dynamic link = shell.CreateShortcut(path);
        if (File.Exists(path) && !string.Equals((string)link.TargetPath, Paths.Executable, StringComparison.OrdinalIgnoreCase))
            throw new IOException($"\"{safe}\" already exists there and belongs to another program. Pick another name.");
        link.TargetPath = Paths.Executable;
        link.Arguments = arguments;
        link.WorkingDirectory = Path.GetDirectoryName(Paths.Executable);
        link.IconLocation = iconFile + ",0";
        link.Save();
        Logger.Write($"Created shortcut {path}");
        return path;
    }

    /// <summary>
    /// Reads a place id from a number, a roblox.com/games link or a roblox:// link.
    /// Private server codes are dropped on purpose: a shortcut file is easy to share by accident.
    /// </summary>
    public static long? ParsePlaceId(string text)
    {
        text = text.Trim();
        if (long.TryParse(text, out var id) && id > 0) return id;
        var m = System.Text.RegularExpressions.Regex.Match(text, @"(?:roblox\.com/(?:[a-z]{2}(?:-[a-z]{2})?/)?games/|placeId=)(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return m.Success && long.TryParse(m.Groups[1].Value, out id) ? id : null;
    }

    public static string GameUri(long placeId) => $"roblox://experiences/start?placeId={placeId}";
}
