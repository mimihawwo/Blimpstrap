using System.Windows.Media;

namespace Mimistrap.Core;

public record InstalledFont(string Name, string File)
{
    public FontFamily Family => new(File.Length == 0 ? "Segoe UI" : Name);
    public override string ToString() => Name;
}

/// <summary>Fonts on this PC that Roblox can read: single TTF and OTF files.</summary>
public static class InstalledFonts
{
    private static readonly Lazy<Task<List<InstalledFont>>> List = new(() => Task.Run(() =>
    {
        var fonts = new List<InstalledFont>();
        foreach (var family in Fonts.SystemFontFamilies)
            try
            {
                // the normal weight stands for the whole family
                var face = new Typeface(family, System.Windows.FontStyles.Normal, System.Windows.FontWeights.Normal, System.Windows.FontStretches.Normal);
                if (face.TryGetGlyphTypeface(out var g) && g.FontUri.IsFile && !g.Symbol
                    && Path.GetExtension(g.FontUri.LocalPath).ToLowerInvariant() is ".ttf" or ".otf") fonts.Add(new(family.Source, g.FontUri.LocalPath));
            }
            catch (Exception ex) { Logger.Write(ex, "A font could not be read"); }
        return fonts.OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }));

    public static Task<List<InstalledFont>> GetAsync() => List.Value;

    /// <summary>A font file as something WPF can draw with, or null if it can't.</summary>
    public static FontFamily? FromFile(string file)
    {
        try
        {
            var g = new GlyphTypeface(new Uri(file));
            var name = g.Win32FamilyNames.TryGetValue(System.Globalization.CultureInfo.GetCultureInfo("en-US"), out var en) ? en : g.Win32FamilyNames.Values.First();
            return new FontFamily(new Uri(Path.GetDirectoryName(file) + Path.DirectorySeparatorChar), $"./{Uri.EscapeDataString(Path.GetFileName(file))}#{name}");
        }
        catch (Exception ex) { Logger.Write(ex, "A font can't be shown"); return null; }
    }
}
