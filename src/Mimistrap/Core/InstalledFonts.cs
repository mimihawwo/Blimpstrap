using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;

namespace Mimistrap.Core;

/// <param name="Own">Set for a font that Windows doesn't know by name.</param>
public record InstalledFont(string Name, string File, FontFamily? Own = null)
{
    public FontFamily Family => Own ?? new(File.Length == 0 ? "Segoe UI" : Name);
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
                var face = new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                if (face.TryGetGlyphTypeface(out var g) && g.FontUri.IsFile && !g.Symbol
                    && Path.GetExtension(g.FontUri.LocalPath).ToLowerInvariant() is ".ttf" or ".otf") fonts.Add(new(family.Source, g.FontUri.LocalPath));
            }
            catch (Exception ex) { Logger.Write(ex, "A font could not be read"); }
        return fonts.OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }));

    public static Task<List<InstalledFont>> GetAsync() => List.Value;

    private static readonly Dictionary<string, FontFamily?> Shown = new();

    /// <summary>A stored font file as something WPF can draw with, or null if it can't.</summary>
    public static FontFamily? FromFile(string file)
    {
        if (Shown.TryGetValue(file, out var family)) return family;
        try { family = Fonts.GetFontFamilies(new Uri(Copy(file))).FirstOrDefault(); }
        catch (Exception ex) { Logger.Write(ex, "A font can't be shown"); }
        return Shown[file] = family;
    }

    /// <summary>
    /// Copies a font to a temporary folder of its own, with a plain name. WPF remembers which fonts a folder had when it was first read,
    /// so a font added later is not found there, and it can't open names with brackets. It also keeps the file open.
    /// </summary>
    private static string Copy(string file)
    {
        var data = File.ReadAllBytes(file);
        var folder = Path.Combine(Path.GetTempPath(), "Blimpstrap", "Fonts", Convert.ToHexStringLower(SHA256.HashData(data))[..16]);
        var copy = Path.Combine(folder, data.AsSpan().StartsWith("OTTO"u8) ? "font.otf" : "font.ttf");
        if (new FileInfo(copy) is { Exists: true } old && old.Length == data.Length) return copy;
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(copy, data);
        return copy;
    }

    /// <summary>
    /// Draws emoji in their colours. WPF itself only draws them in black.
    /// Reads the font's COLR table (which shapes a character is made of) and its CPAL table (their colours).
    /// </summary>
    /// <returns>One drawing for each character, or null when the font has no such tables or characters.</returns>
    public static List<Drawing>? Emoji(string file, params int[] characters)
    {
        var data = File.ReadAllBytes(file);
        int U16(int at) => BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(at));
        int U32(int at) => BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(at));
        int Table(string name) => Enumerable.Range(0, U16(4)).Select(i => 12 + i * 16)
            .Where(at => System.Text.Encoding.ASCII.GetString(data, at, 4) == name).Select(at => U32(at + 8)).FirstOrDefault();

        int shapes = Table("COLR"), colours = Table("CPAL");
        if (shapes == 0 || colours == 0) return null;
        int glyphs = shapes + U32(shapes + 4), layers = shapes + U32(shapes + 8), palette = colours + U32(colours + 8) + U16(colours + 12) * 4;
        var face = new GlyphTypeface(new Uri(Copy(file)));
        var drawings = new List<Drawing>();
        foreach (var c in characters)
        {
            if (!face.CharacterToGlyphMap.TryGetValue(c, out var glyph)) return null;
            var entry = Enumerable.Range(0, U16(shapes + 2)).Select(i => glyphs + i * 6).FirstOrDefault(at => U16(at) == glyph);
            if (entry == 0) return null;
            var group = new DrawingGroup();
            for (int i = 0; i < U16(entry + 4); i++)
            {
                int layer = layers + (U16(entry + 2) + i) * 4, colour = palette + U16(layer + 2) * 4;
                var brush = U16(layer + 2) == 0xFFFF ? Brushes.Black // "the text colour"
                    : new SolidColorBrush(Color.FromArgb(data[colour + 3], data[colour + 2], data[colour + 1], data[colour]));
                group.Children.Add(new GeometryDrawing(brush, null, face.GetGlyphOutline((ushort)U16(layer), 100, 100)));
            }
            drawings.Add(group);
        }
        return drawings;
    }
}
