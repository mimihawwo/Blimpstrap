using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mimistrap.Core;

/// <summary>One of our shortcuts on the desktop or in the Start menu.</summary>
public record Shortcut(string File, string Arguments, string Icon)
{
    public string Name => Path.GetFileNameWithoutExtension(File);
    public string Folder => Path.GetDirectoryName(File)!;
}

/// <summary>Creates, finds and removes .lnk files. Only shortcuts that open Blimpstrap are ever changed.</summary>
public static class Shortcuts
{
    /// <summary>Settable so tests never touch the real folders.</summary>
    public static string Desktop { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    public static string StartMenu { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.Programs);

    private static dynamic Shell() => Activator.CreateInstance(
        Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("Windows Script Host is not available."))!;

    private static bool IsOurs(string? target) => Paths.Same(target, Environment.ProcessPath) || Paths.Same(target, Paths.InstalledExe);

    public static List<Shortcut> Ours()
    {
        var found = new List<Shortcut>();
        dynamic shell = Shell();
        foreach (var folder in new[] { Desktop, StartMenu }.Where(Directory.Exists))
            foreach (var file in Directory.GetFiles(folder, "*.lnk"))
                try
                {
                    dynamic link = shell.CreateShortcut(file);
                    if (IsOurs((string)link.TargetPath)) found.Add(new(file, (string)link.Arguments, ((string)link.IconLocation).Split(',')[0]));
                }
                catch (Exception ex) { Logger.Write(ex, "A shortcut could not be read"); }
        return found;
    }

    public static string Create(string folder, string name, string arguments, string iconFile)
    {
        var safe = string.Concat(name.Trim().Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).TrimEnd('.', ' ');
        if (safe.Length == 0) throw new ArgumentException("The shortcut needs a name.");
        var path = Path.Combine(folder, safe + ".lnk");
        dynamic link = Shell().CreateShortcut(path);
        if (File.Exists(path) && !IsOurs((string)link.TargetPath))
            throw new IOException($"\"{safe}\" already exists there and belongs to another program. Pick another name.");
        if (File.Exists(path) && !string.Equals((string)link.Arguments, arguments, StringComparison.OrdinalIgnoreCase))
            throw new IOException($"\"{safe}\" already exists there for something else. Pick another name.");
        Point(link, arguments, iconFile);
        Logger.Write("Created a shortcut");
        return path;
    }

    private static void Point(dynamic link, string arguments, string icon)
    {
        link.TargetPath = Paths.Executable;
        link.Arguments = arguments;
        link.WorkingDirectory = Path.GetDirectoryName(Paths.Executable);
        link.IconLocation = icon + ",0";
        link.Save();
    }

    /// <summary>Lets an existing shortcut open the installed program.</summary>
    public static void Retarget(Shortcut s) => Point(Shell().CreateShortcut(s.File), s.Arguments, s.Icon);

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

    /// <summary>Turns a picture into an icon file, for a game's own picture on its shortcut.</summary>
    public static string SaveIcon(BitmapSource picture, string name)
    {
        var small = new TransformedBitmap(picture, new ScaleTransform(256.0 / picture.PixelWidth, 256.0 / picture.PixelHeight));
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(small) } };
        using var data = new MemoryStream();
        png.Save(data);
        Paths.EnsureCreated();
        var path = Path.Combine(Paths.Icons, name + ".ico");
        using var w = new BinaryWriter(File.Create(path));
        w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)1); // an icon file with one picture
        w.Write((byte)0); w.Write((byte)0); w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)32); // 0 means 256
        w.Write((uint)data.Length); w.Write(22u);
        w.Write(data.ToArray());
        return path;
    }
}
