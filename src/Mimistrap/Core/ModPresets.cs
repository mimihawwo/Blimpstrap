using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Windows.Media.Imaging;

namespace Mimistrap.Core;

/// <summary>
/// The choices on the Classic Roblox page. <see cref="ModSettings.Presets"/> maps a slot to a built-in choice ("2013", "old")
/// or to a file name in <see cref="Paths.PresetFiles"/>. A slot that is missing means Roblox's own file.
/// </summary>
public static class ModPresets
{
    public const string Cursor = "cursor", DeathSound = "death-sound", CharacterSounds = "character-sounds",
        Font = "font", Emoji = "emoji", AvatarBackground = "avatar-background";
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
    internal static Dictionary<string, Func<byte[]>> Files(ModSettings mods, IEnumerable<string> fontFamilies, Func<string, byte[]> original)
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

        // ouch.ogg, the sound from 2022 to 2025, is still shipped but no longer the default
        Own(DeathSound, @"content\sounds\oof.ogg");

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

        Own(Emoji, @"content\fonts\TwemojiMozilla.ttf");
        if (mods.Presets.GetValueOrDefault(AvatarBackground) == "old") BuiltIn(@"ExtraContent\places\Mobile.rbxl", "avatar-background.rbxl");
        foreach (var side in SkySides) Own(Sky(side), $@"PlatformContent\pc\textures\sky\sky512_{side}.tex");
        return files;
    }

    private static byte[] UseCustomFont(byte[] json)
    {
        var family = JsonNode.Parse(json)!;
        foreach (var face in family["faces"]!.AsArray()) face!["assetId"] = "rbxasset://fonts/CustomFont.ttf";
        return System.Text.Encoding.UTF8.GetBytes(family.ToJsonString());
    }

    private static byte[] Asset(string name)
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
        }
        name = Guid.NewGuid().ToString("N")[..8] + "-" + name;
        Directory.CreateDirectory(Paths.PresetFiles);
        File.WriteAllBytes(Path.Combine(Paths.PresetFiles, name), data);
        return name;
    }

    /// <summary>The name the user knows for a stored file.</summary>
    public static string DisplayName(string value) => value.Length > 9 && value[8] == '-' ? value[9..] : value;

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
