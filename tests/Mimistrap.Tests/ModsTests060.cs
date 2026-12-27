using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mimistrap.Core;
using Mimistrap.Views.Pages;

namespace Mimistrap.Tests;

/// <summary>The Mods page of 0.6.0: font sample, preview pictures and picker, own cursors.</summary>
public sealed class ModsTests060 : IDisposable
{
    private readonly string _oldBase = Paths.Base;
    private readonly string? _oldRoot = Paths.RobloxRoot;
    private readonly string _dir = Directory.CreateTempSubdirectory("mimi").FullName;

    public ModsTests060() { Paths.Base = Path.Combine(_dir, "base"); Paths.RobloxRoot = null; Paths.EnsureCreated(); }
    public void Dispose() { Paths.Base = _oldBase; Paths.RobloxRoot = _oldRoot; Directory.Delete(_dir, true); }

    /// <summary>Controls need a thread of this kind.</summary>
    private static void OnUiThread(Action test)
    {
        ExceptionDispatchInfo? failed = null;
        var thread = new Thread(() => { try { test(); } catch (Exception ex) { failed = ExceptionDispatchInfo.Capture(ex); } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failed?.Throw();
    }

    private static string WindowsFont(string file) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), file);

    // --- font ---

    private static byte[] Render(TextBlock text)
    {
        var copy = new TextBlock { Text = "The quick brown fox 123", FontSize = 16, FontFamily = text.FontFamily, Foreground = Brushes.Black };
        copy.Measure(new Size(400, 40));
        copy.Arrange(new Rect(0, 0, 400, 40));
        var bitmap = new RenderTargetBitmap(400, 40, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(copy);
        var pixels = new byte[400 * 40 * 4];
        bitmap.CopyPixels(pixels, 400 * 4, 0);
        return pixels;
    }

    private static int Different(byte[] a, byte[] b) => Enumerable.Range(0, a.Length / 4).Count(i => a[i * 4 + 3] != b[i * 4 + 3]);

    private static string Face(TextBlock text)
    {
        Assert.True(new Typeface(text.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal).TryGetGlyphTypeface(out var face));
        return face.FamilyNames.Values.First();
    }

    [Fact]
    public void The_sample_is_drawn_in_each_font_that_is_chosen() => OnUiThread(() =>
    {
        var mods = new ModSettings();
        var picker = new FontPicker(mods);
        Assert.Equal(Visibility.Collapsed, picker.Sample.Visibility);
        var normal = Render(new TextBlock());
        Assert.Contains(normal, b => b != 0);

        // One after another: WPF only knew the fonts that were in the folder at the first one
        foreach (var (file, name) in new[] { ("comic.ttf", "Comic Sans MS"), ("impact.ttf", "Impact"), ("georgia.ttf", "Georgia") })
        {
            picker.Use(WindowsFont(file));
            Assert.EndsWith("-" + file, mods.Presets[ModPresets.Font]);
            Assert.Equal(Visibility.Visible, picker.Sample.Visibility);
            Assert.Equal(name, Face(picker.Sample));
            Assert.True(Different(normal, Render(picker.Sample)) > 500);
        }

        picker.Use(null);
        Assert.Equal(Visibility.Collapsed, picker.Sample.Visibility);
        Assert.Empty(mods.Presets);
    });

    [Theory]
    [InlineData("My Font.ttf")]
    [InlineData("My Font [bold] (1).ttf")]
    [InlineData("100% #1 schön.TTF")]
    public void A_font_file_with_any_name_shows_in_the_sample(string name) => OnUiThread(() =>
    {
        var source = Path.Combine(_dir, name);
        File.Copy(WindowsFont("impact.ttf"), source);
        var mods = new ModSettings();
        var picker = new FontPicker(mods);
        picker.Use(source);
        Assert.Equal("Impact", Face(picker.Sample));
        var shown = Render(picker.Sample);
        // Windows smooths an installed font and a font file slightly differently: about 1 pixel here, against 1500 for another font
        Assert.True(Different(Render(new TextBlock { FontFamily = new FontFamily("Impact") }), shown) < 20);
        Assert.True(Different(Render(new TextBlock()), shown) > 500);
        // the stored file stays free, so it can be deleted when another font is chosen
        File.Delete(Path.Combine(Paths.PresetFiles, mods.Presets[ModPresets.Font]));
    });

    // --- own cursor ---

    private string Png(string name, int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i += 4) pixels[i + 2] = pixels[i + 3] = 255; // solid red
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4)));
        var file = Path.Combine(_dir, name);
        using var s = File.Create(file);
        encoder.Save(s);
        return file;
    }

    [Theory]
    [InlineData(200, 100, 64, 32)]
    [InlineData(16, 32, 32, 64)]
    [InlineData(80, 80, 64, 64)]
    [InlineData(1000, 1, 64, 1)]
    public void An_own_cursor_becomes_64_x_64_and_keeps_its_shape(int width, int height, int shownWidth, int shownHeight)
    {
        var stored = Path.Combine(Paths.PresetFiles, ModPresets.AddFile(ModPresets.Cursor, Png("c.png", width, height)));
        var picture = BitmapFrame.Create(new MemoryStream(File.ReadAllBytes(stored)));
        Assert.Equal((64, 64), (picture.PixelWidth, picture.PixelHeight));
        var red = Pictures.Trim(picture);
        Assert.Equal((shownWidth, shownHeight), (red.PixelWidth, red.PixelHeight));
        var pixels = new byte[64 * 64 * 4];
        new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, 64 * 4, 0);
        int middle = (32 * 64 + 32) * 4;
        if (shownHeight > 1) Assert.Equal([0, 0, 255, 255], pixels[middle..(middle + 4)]);
        if (shownWidth < 64 || shownHeight < 64) Assert.Equal(0, pixels[3]); // the corner is empty
    }

    [Fact]
    public void A_cursor_of_the_right_size_is_not_touched()
    {
        var source = Png("c.png", 64, 64);
        Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(Path.Combine(Paths.PresetFiles, ModPresets.AddFile(ModPresets.Cursor, source))));
    }

    // --- pictures ---

    [Fact]
    public void Robloxs_own_file_is_found_even_when_a_mod_replaced_it()
    {
        const string file = @"content\textures\a.png";
        Assert.Null(ModPresets.RobloxFile(file));
        var version = Path.Combine(Paths.Versions, "version-aaaaaaaaaaaaaaaa");
        void Put(string path) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, "x"); }
        Put(Path.Combine(version, file));
        Assert.Null(ModPresets.RobloxFile(file)); // not a finished install
        Put(Path.Combine(version, "RobloxPlayerBeta.exe"));
        Assert.Equal(Path.Combine(version, file), ModPresets.RobloxFile(file));
        Put(Path.Combine(version, @".mimistrap\originals", file));
        Assert.Equal(Path.Combine(version, @".mimistrap\originals", file), ModPresets.RobloxFile(file));
    }

    [Fact]
    public void Every_old_menu_has_a_name_and_a_picture_for_each_option()
    {
        foreach (var p in EnginePresets.All.Where(p => p.Section == "Classic menus"))
        {
            var options = ClassicPage.Menus[p.Id].Options;
            Assert.Equal(p.Options.Length, options.Length);
            Assert.All(options.Where(o => o.Picture is not ("backpack-new" or "home-new" or "")), o => Assert.NotNull(Pictures.Embedded(o.Picture))); // no clean picture of that one exists yet
        }
        foreach (var size in new[] { "", "@2x", "@3x" }) Assert.NotEmpty(ModPresets.Asset($"logo-2021{size}.png")); // goes with the old top bar
        // the names belong to these flags
        var menu = EnginePresets.All.Single(p => p.Id == "old-menu").Options;
        Assert.Equal(("100", "0"), (menu[1].Flags["FIntNewInGameMenuPercentRollout3"], menu[2].Flags["FIntNewInGameMenuPercentRollout3"]));
        Assert.Null(Pictures.Embedded("no such picture"));
    }

    [Fact]
    public void Pictures_come_from_cursors_sky_files_and_colour_fonts()
    {
        Assert.NotNull(Pictures.Cursor(ModPresets.Asset("cursor-2006.png")));
        Assert.Null(Pictures.Cursor(null));
        var sky = Path.Combine(Paths.PresetFiles, ModPresets.AddFile(ModPresets.Sky("up"), Png("my_up.png", 64, 64)));
        Assert.Equal("my_up", ModPresets.DisplayName(Path.GetFileName(sky)));
        Assert.Equal(512, Assert.IsAssignableFrom<BitmapSource>(Pictures.Sky(sky)).PixelWidth);
        Assert.Null(Pictures.Sky(Path.Combine(_dir, "gone.tex")));

        var emoji = InstalledFonts.Emoji(WindowsFont("seguiemj.ttf"), 0x1F600)!;
        var colours = ((DrawingGroup)Assert.Single(emoji)).Children.Cast<GeometryDrawing>().Select(d => ((SolidColorBrush)d.Brush).Color).Distinct();
        Assert.True(colours.Count() > 1);
        Assert.Null(Pictures.Emoji(WindowsFont("arial.ttf"))); // no colours in it
    }

    // --- picker ---

    [Fact]
    public void The_picker_shows_names_and_reports_only_changes() => OnUiThread(() =>
    {
        var picker = new PreviewPicker("Cursor");
        var picked = new List<string?>();
        picker.Chosen += picked.Add;
        PreviewChoice[] choices = [new(null, "Roblox's own", () => Pictures.Embedded("esc-current")), new("a", "No picture"), new("b", "Broken", () => throw new IOException())];
        picker.Show(choices, "a");
        Assert.Equal("No picture", picker.Label);
        Assert.Null(choices[2].Picture);

        picker.Pick(1);
        Assert.Empty(picked);
        picker.Pick(0);
        picker.Pick(2);
        Assert.Equal([null, "b"], picked);

        picker.Show(choices, "something else");
        Assert.Equal("Set by hand", picker.Label);
    });
}
