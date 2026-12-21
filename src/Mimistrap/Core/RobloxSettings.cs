using System.Globalization;
using System.Xml.Linq;

namespace Mimistrap.Core;

/// <summary>One value in Roblox's own settings file. Type is the name of its XML element.</summary>
public record RobloxSetting(string Name, string Type, string Default);

/// <summary>
/// Reads and changes the file where Roblox keeps what you choose under Esc, Settings.
/// Only the value that is asked for changes, everything else in the file stays.
/// Which values exist and where they are comes from Fishstrap's GlobalSettingsManager (MIT).
/// </summary>
public class RobloxSettings
{
    public static readonly RobloxSetting
        FrameRate = new("FramerateCap", "int", "-1"), // -1 is Roblox's own default, and 0 breaks the renderer
        Quality = new("SavedQualityLevel", "token", "0"), // 0 is automatic
        Fullscreen = new("Fullscreen", "bool", "false"),
        Volume = new("MasterVolume", "float", "1"),
        MouseSensitivity = new("MouseSensitivity", "float", "1"),
        InvertCamera = new("CameraYInverted", "bool", "false"),
        TextSize = new("PreferredTextSize", "token", "1"),
        Transparency = new("PreferredTransparency", "float", "1"),
        ReducedMotion = new("ReducedMotion", "bool", "false"),
        Statistics = new("PerformanceStatsVisible", "bool", "false"),
        VR = new("VREnabled", "bool", "false");

    /// <summary>Settable so tests never touch the real file.</summary>
    public static string Folder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox");

    /// <summary>The number in the name goes up now and then. The highest one is in use.</summary>
    public static string FilePath => (Directory.Exists(Folder) ? Directory.GetFiles(Folder, "GlobalBasicSettings_*.xml") : [])
        .Select(f => (File: f, Number: int.TryParse(Path.GetFileNameWithoutExtension(f)["GlobalBasicSettings_".Length..], out var n) ? n : -1))
        .Where(f => f.Number >= 0).OrderByDescending(f => f.Number).Select(f => f.File).FirstOrDefault()
        ?? Path.Combine(Folder, "GlobalBasicSettings_13.xml");

    /// <summary>The file as it was before the first change made here.</summary>
    public static string BackupPath => Path.Combine(Paths.Base, "RobloxSettings.original.xml");

    public static bool Exists => File.Exists(FilePath);

    private readonly XDocument _doc;
    private readonly string _file;

    private RobloxSettings(XDocument doc, string file) { _doc = doc; _file = file; }

    public static RobloxSettings Load()
    {
        var file = FilePath;
        return new(File.Exists(file) ? XDocument.Load(file, LoadOptions.PreserveWhitespace) : Empty(), file);
    }

    /// <summary>Holds no values, so Roblox uses its own defaults for all that isn't set here.</summary>
    private static XDocument Empty() => XDocument.Parse("""
        <roblox version="4">
        	<External>null</External>
        	<External>nil</External>
        	<Item class="UserGameSettings" referent="RBX17633EFA9BBD402199582E10A8C7E8F2">
        		<Properties>
        		</Properties>
        	</Item>
        </roblox>
        """, LoadOptions.PreserveWhitespace);

    private XElement? Values => _doc.Descendants("Item").FirstOrDefault(i => (string?)i.Attribute("class") == "UserGameSettings")?.Element("Properties");
    private static XElement? Find(XElement? values, RobloxSetting s) => values?.Elements().FirstOrDefault(e => (string?)e.Attribute("name") == s.Name);

    public string Get(RobloxSetting s) => Find(Values, s)?.Value.Trim() is { Length: > 0 } v ? v : s.Default;
    public bool On(RobloxSetting s) => Get(s).Equals("true", StringComparison.OrdinalIgnoreCase);
    public double Number(RobloxSetting s) => double.TryParse(Get(s), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n)
        ? n : double.Parse(s.Default, CultureInfo.InvariantCulture);

    /// <summary>Changes one value in the file as it is now, not as it was when the page opened.</summary>
    public static void Set(RobloxSetting setting, string value)
    {
        if (setting == FrameRate && value == "0") value = "-1";
        var now = Load();
        var values = now.Values ?? throw new InvalidDataException("Roblox's settings file looks different than expected, so nothing was changed.");
        if (Find(values, setting) is { } e) e.Value = value;
        else values.Add(new XElement(setting.Type, new XAttribute("name", setting.Name), value), "\n");
        now.Save();
    }

    public static void Set(RobloxSetting s, bool on) => Set(s, on ? "true" : "false");
    public static void Set(RobloxSetting s, double number) => Set(s, number.ToString("0.###", CultureInfo.InvariantCulture));

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        if (File.Exists(_file) && !File.Exists(BackupPath)) { File.Copy(_file, BackupPath); Unlock(BackupPath); }
        Write(temp => _doc.Save(temp, SaveOptions.DisableFormatting), _file);
    }

    /// <summary>Written next to the file and then swapped in, so a crash never leaves half a file. A lock stays on.</summary>
    private static void Write(Action<string> write, string file)
    {
        var locked = Locked;
        var temp = file + ".blimpstrap";
        try
        {
            write(temp);
            if (locked) Unlock(file);
            File.Move(temp, file, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
            if (locked) Locked = true;
        }
    }

    public static bool HasBackup => File.Exists(BackupPath);

    public static void RestoreOriginal()
    {
        Write(temp => File.Copy(BackupPath, temp, true), FilePath);
        File.Delete(BackupPath);
    }

    private static void Unlock(string file) => File.SetAttributes(file, File.GetAttributes(file) & ~FileAttributes.ReadOnly);

    /// <summary>Read-only file: Roblox reads it but can't write its own changes back.</summary>
    public static bool Locked
    {
        get => File.Exists(FilePath) && File.GetAttributes(FilePath).HasFlag(FileAttributes.ReadOnly);
        set
        {
            var file = FilePath;
            if (!File.Exists(file)) { if (!value) return; new RobloxSettings(Empty(), file).Save(); }
            if (value) File.SetAttributes(file, File.GetAttributes(file) | FileAttributes.ReadOnly);
            else Unlock(file);
        }
    }
}
