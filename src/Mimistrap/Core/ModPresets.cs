using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mimistrap.Core;

/// <summary>
/// The choices on the Mods page. <see cref="ModSettings.Presets"/> maps a slot to a built-in choice ("2013", "old")
/// or to a file name in <see cref="Paths.PresetFiles"/>. A slot that is missing means Roblox's own file.
/// </summary>
public static class ModPresets
{
    public const string Cursor = "cursor", DeathSound = "death-sound", CharacterSounds = "character-sounds",
        Font = "font", MenuFont = "menu-font", Emoji = "emoji", AvatarBackground = "avatar-background";
    /// <summary><see cref="Views.GameOverlay"/> draws these over the game. The top bar also changes two pictures.</summary>
    public const string Joining = "joining-screen", TopBar = "top-bar", EscapeMenu = "escape-menu";
    public static readonly string[] JoiningStyles = ["2017", "2018", "2022"];

    /// <summary>One of <see cref="JoiningStyles"/>, or null for Roblox's own.</summary>
    public static string? JoiningStyle(Settings s) =>
        s.Mods.Presets.TryGetValue(Joining, out var style) ? JoiningStyles.Contains(style) ? style : null
        : s.FastFlags[TiltFlag]?.ToString().Equals("False", StringComparison.OrdinalIgnoreCase) == true ? "2022" : null;

    /// <summary>How the 2022 screen was chosen up to 0.10.4. It only worked with Fleasion.</summary>
    public const string TiltFlag = "FFlagEnableTiltLoadingScreen5";

    /// <summary>Drawn over today's centre menu, so it goes together with option 2 of "old-menu".</summary>
    public static bool HasOldEscapeMenu(Settings s) => s.Mods.Presets.GetValueOrDefault(EscapeMenu) == "2015";

    /// <summary>The bar of 2020 (preset "old-topbar") with other pictures and a dark strip behind it.</summary>
    public static bool HasWideTopBar(Settings s) => s.Mods.Presets.GetValueOrDefault(TopBar) == "2015";

    public const string FontFamilies = @"content\fonts\families";
    public static readonly string[] SkySides = ["bk", "dn", "ft", "lf", "rt", "up"];
    public static string Sky(string side) => "sky-" + side;

    /// <summary>Emoji fonts from github.com/bloxstraplabs/rbxcustom-fontemojis. Key = stored file name.</summary>
    private static readonly Dictionary<string, (string File, string Sha256)> EmojiFonts = new()
    {
        ["windows11.ttf"] = ("Win1122H2SegoeUIEmoji.ttf", "4e3cec7d1995b6d74102c0b4669e4507ac35cbf9a9830a93ac14c6e40dfe36a9"),
        ["windows10.ttf"] = ("Win10April2018SegoeUIEmoji.ttf", "7c0244dd8eeb7c6bdecdfc3f9e59833527fc18a66d0295ce47339069692a2b4f"),
        ["windows8.ttf"] = ("Win8.1SegoeUIEmoji.ttf", "86be288eed6561684be645f671409210c914815e3833a0fc3b587cbf64c03928"),
    };

    /// <summary>Files to place in the Roblox folder for the current choices.</summary>
    /// <param name="fontFamilies">Names of Roblox's own font family files.</param>
    /// <param name="original">Reads Roblox's own version of a file, also when a mod has replaced it.</param>
    public static Dictionary<string, Func<byte[]>> Files(ModSettings mods, IEnumerable<string> fontFamilies, Func<string, byte[]> original)
    {
        var files = new Dictionary<string, Func<byte[]>>(StringComparer.OrdinalIgnoreCase);
        void BuiltIn(string target, string asset) => files[target] = () => Asset(asset);
        bool Own(string slot, params string[] targets)
        {
            if (!mods.Presets.TryGetValue(slot, out var name) || !IsFile(name)) return false;
            var path = Path.Combine(Paths.PresetFiles, name);
            if (!File.Exists(path)) { Logger.Write($"The file for {slot} is missing, using Roblox's own"); return false; }
            foreach (var t in targets) files[t] = () => File.ReadAllBytes(path);
            return true;
        }

        const string arrow = @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png", far = @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png";
        if (mods.Presets.GetValueOrDefault(Cursor) is "2006" or "2013")
        {
            BuiltIn(arrow, $"cursor-{mods.Presets[Cursor]}.png");
            BuiltIn(far, $"cursor-far-{mods.Presets[Cursor]}.png");
        }
        else Own(Cursor, arrow, far);

        // the sound from 2022 to 2025 still comes with Roblox, only nothing plays it
        if (mods.Presets.GetValueOrDefault(DeathSound) == "ouch") files[@"content\sounds\oof.ogg"] = () => original(@"content\sounds\ouch.ogg");
        else Own(DeathSound, @"content\sounds\oof.ogg");

        if (mods.Presets.GetValueOrDefault(CharacterSounds) == "old")
        {
            BuiltIn(@"content\sounds\action_footsteps_plastic.mp3", "walk.mp3");
            BuiltIn(@"content\sounds\action_jump.mp3", "jump.mp3");
            BuiltIn(@"content\sounds\action_get_up.mp3", "getup.mp3");
            // these did not exist back then
            BuiltIn(@"content\sounds\action_falling.ogg", "silent.ogg");
            foreach (var s in new[] { "action_jump_land", "action_swim", "impact_water" }) BuiltIn($@"content\sounds\{s}.mp3", "silent.mp3");
        }

        if (Own(Font, @"content\fonts\CustomFont.ttf"))
            foreach (var family in fontFamilies.Where(f => f != "NotoSansCJKFallback.json")) // keeps Chinese, Japanese and Korean readable
            {
                var target = Path.Combine(FontFamilies, family);
                files[target] = () => UseCustomFont(original(target));
            }

        else if (OldFonts.TryGetValue(mods.Presets.GetValueOrDefault(MenuFont) ?? "", out var faces) && fontFamilies.Contains("BuilderSans.json", StringComparer.OrdinalIgnoreCase))
        {
            const string menus = FontFamilies + @"\BuilderSans.json"; // the font of Roblox's own menus and Home
            files[menus] = () => UseFaces(original(menus), faces);
        }

        if (mods.Presets.GetValueOrDefault(TopBar) == "2015")
            for (int i = 1; i <= 3; i++)
            {
                int times = i;
                var size = times == 1 ? "" : $"@{times}x";
                files[$@"content\textures\ui\TopBar\coloredlogo{size}.png"] = () => Views.WideTopBar.LinesInsteadOfLogo(original(@"content\textures\ui\Menu\Hamburger@2x.png"), times);
                files[$@"content\textures\ui\TopBar\iconBase{size}.png"] = () => Views.WideTopBar.Nothing(times);
            }

        Own(Emoji, @"content\fonts\TwemojiMozilla.ttf");
        if (mods.Presets.GetValueOrDefault(AvatarBackground) == "old") BuiltIn(@"ExtraContent\places\Mobile.rbxl", "avatar-background.rbxl");
        foreach (var side in SkySides) Own(Sky(side), $@"PlatformContent\pc\textures\sky\sky512_{side}.tex");
        return files;
    }

    /// <summary>Older fonts for Roblox's menus, by the lightest weight each file is used for. All of them are in today's client.</summary>
    private static readonly Dictionary<string, (int From, string File)[]> OldFonts = new()
    {
        // Roblox replaced Gotham with Montserrat, which looks almost the same
        ["2020"] = [(0, "Montserrat-Regular.ttf"), (500, "Montserrat-Medium.ttf"), (600, "Montserrat-Bold.ttf"), (800, "Montserrat-Black.ttf")],
        ["2014"] = [(0, "SourceSansPro-Light.ttf"), (400, "SourceSansPro-Regular.ttf"), (600, "SourceSansPro-Semibold.ttf"), (700, "SourceSansPro-Bold.ttf")],
    };

    private static byte[] UseFaces(byte[] json, (int From, string File)[] faces)
    {
        var family = JsonNode.Parse(json)!;
        foreach (var face in family["faces"]!.AsArray())
            face!["assetId"] = "rbxasset://fonts/" + faces.Last(f => f.From <= (int)face["weight"]!).File;
        return System.Text.Encoding.UTF8.GetBytes(family.ToJsonString());
    }

    private static byte[] UseCustomFont(byte[] json)
    {
        var family = JsonNode.Parse(json)!;
        foreach (var face in family["faces"]!.AsArray()) face!["assetId"] = "rbxasset://fonts/CustomFont.ttf";
        return System.Text.Encoding.UTF8.GetBytes(family.ToJsonString());
    }

    /// <summary>Where Roblox's own version of a file is in the installed client, also when a mod has replaced it. Null when there is none.</summary>
    /// <param name="asInGame">The one that a mod has put in its place, if there is one.</param>
    public static string? RobloxFile(string file, bool asInGame = false)
    {
        if (!Directory.Exists(Paths.Versions)) return null;
        return new DirectoryInfo(Paths.Versions).GetDirectories("version-*").Where(d => File.Exists(Path.Combine(d.FullName, "RobloxPlayerBeta.exe")))
            .OrderByDescending(d => d.CreationTimeUtc)
            .SelectMany(d => new[] { asInGame ? "" : Path.Combine(d.FullName, ".mimistrap", "originals", file), Path.Combine(d.FullName, file) }) // see Modifications
            .FirstOrDefault(File.Exists);
    }

    public static byte[] Asset(string name)
    {
        using var stream = typeof(ModPresets).Assembly.GetManifestResourceStream("Mods/" + name) ?? throw new FileNotFoundException(name);
        var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    /// <summary>True for a plain file name, false for a built-in choice or anything with a folder in it.</summary>
    internal static bool IsFile(string? value) => value is not null && value.Trim('.', ' ').Contains('.') && Path.GetFileName(value) == value;

    /// <summary>Changes a slot. Null means default. The old file is deleted once the change is saved and Roblox starts.</summary>
    public static void Set(ModSettings mods, string slot, string? value)
    {
        if (mods.Presets.Remove(slot, out var old) && old != value && IsFile(old) && !EmojiFonts.ContainsKey(old)) mods.Removed.Add(old);
        if (value is not null) mods.Presets[slot] = value;
    }

    /// <summary>Checks a file the user picked and stores a copy. Returns the value for <see cref="Set"/>.</summary>
    public static string AddFile(string slot, string source)
    {
        if (new FileInfo(source).Length > 100 << 20) throw new InvalidDataException("This file is larger than 100 MB.");
        var name = Path.GetFileName(source);
        byte[] data;
        if (slot.StartsWith("sky-"))
        {
            data = SkyTexture.FromImage(source);
            name = Path.GetFileNameWithoutExtension(source) + ".tex";
        }
        else
        {
            data = File.ReadAllBytes(source);
            var start = data.AsSpan(0, Math.Min(data.Length, 64));
            bool ttf = start.StartsWith((ReadOnlySpan<byte>)[0, 1, 0, 0]);
            var problem = slot switch
            {
                Cursor when !IsPng(data) => "This is not a PNG picture.",
                DeathSound when !start.StartsWith("OggS"u8) || start.IndexOf("vorbis"u8) < 0 => "This is not an OGG Vorbis sound.",
                Font when !ttf && !start.StartsWith("OTTO"u8) => "This is not a TTF or OTF font.",
                Emoji when !ttf => "This is not a TTF font.",
                _ => null,
            };
            if (problem is not null) throw new InvalidDataException(problem);
            if (slot == Cursor) data = FitCursor(data);
        }
        name = Guid.NewGuid().ToString("N")[..8] + "-" + name;
        Directory.CreateDirectory(Paths.PresetFiles);
        File.WriteAllBytes(Path.Combine(Paths.PresetFiles, name), data);
        return name;
    }

    /// <summary>The name the user knows for a stored file.</summary>
    public static string DisplayName(string value)
    {
        var name = value.Length > 9 && value[8] == '-' ? value[9..] : value;
        return name.EndsWith(".tex") ? name[..^4] : name; // a sky picture that was converted
    }

    /// <summary>Roblox wants 64 x 64. Any other size is scaled to fit, with empty space where the picture isn't square.</summary>
    private static byte[] FitCursor(byte[] png)
    {
        const int size = 64;
        BitmapSource picture = BitmapFrame.Create(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        if (picture.PixelWidth == size && picture.PixelHeight == size) return png;
        double scale = (double)size / Math.Max(picture.PixelWidth, picture.PixelHeight);
        int Side(int length) => Math.Clamp((int)Math.Round(length * scale), 1, size);
        int width = Side(picture.PixelWidth), height = Side(picture.PixelHeight);
        // premultiplied, so the colour of invisible pixels doesn't bleed into the edges
        picture = new TransformedBitmap(new FormatConvertedBitmap(picture, PixelFormats.Pbgra32, null, 0),
            new ScaleTransform((double)width / picture.PixelWidth, (double)height / picture.PixelHeight));
        var pixels = new byte[size * size * 4];
        picture.CopyPixels(new System.Windows.Int32Rect(0, 0, width, height), pixels, size * 4, ((size - height) / 2 * size + (size - width) / 2) * 4);
        var output = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(BitmapSource.Create(size, size, 96, 96, PixelFormats.Pbgra32, null, pixels, size * 4), PixelFormats.Bgra32, null, 0)));
        encoder.Save(output);
        return output.ToArray();
    }

    private static bool IsPng(byte[] data)
    {
        try { return BitmapDecoder.Create(new MemoryStream(data), BitmapCreateOptions.None, BitmapCacheOption.OnLoad) is PngBitmapDecoder; }
        catch (Exception) { return false; }
    }

    /// <summary>Downloads an emoji font once and checks it against a known hash.</summary>
    public static async Task DownloadEmojiAsync(string name)
    {
        var (file, hash) = EmojiFonts[name];
        bool Matches(byte[] d) => Convert.ToHexStringLower(SHA256.HashData(d)) == hash;

        var path = Path.Combine(Paths.PresetFiles, name);
        if (File.Exists(path) && Matches(await File.ReadAllBytesAsync(path))) return;
        var data = await Http.Client.GetByteArrayAsync("https://github.com/bloxstraplabs/rbxcustom-fontemojis/releases/download/my-phone-is-78-percent/" + file);
        if (!Matches(data)) throw new InvalidDataException("The downloaded emoji font is not the expected file.");
        Directory.CreateDirectory(Paths.PresetFiles);
        await File.WriteAllBytesAsync(path, data);
    }
}
