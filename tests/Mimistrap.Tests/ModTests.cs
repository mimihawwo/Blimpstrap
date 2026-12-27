using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mimistrap.Core;

namespace Mimistrap.Tests;

public sealed class ModTests : IDisposable
{
    private const string A = "version-aaaaaaaaaaaaaaaa", B = "version-bbbbbbbbbbbbbbbb";
    private const string Tex = @"content\textures\a.png", Extra = @"content\textures\extra.png";
    private readonly string _oldBase = Paths.Base;
    private readonly string _dir = Directory.CreateTempSubdirectory("mimi").FullName;
    private readonly Settings _settings = new();
    private readonly State _state = new();

    public ModTests()
    {
        Paths.Base = Path.Combine(_dir, "base"); Paths.RobloxRoot = null; Paths.EnsureCreated();
        Put(A, Tex, "roblox"); Put(A, @"content\sounds\oof.ogg", "roblox");
    }
    public void Dispose() { Paths.Base = _oldBase; Directory.Delete(_dir, true); }

    private static void Put(string version, string file, string content) => WriteFile(Path.Combine(RobloxDeployment.VersionDirectory(version), file), content);
    private static string Get(string file, string version = A) => File.ReadAllText(Path.Combine(RobloxDeployment.VersionDirectory(version), file));
    private static bool Exists(string file, string version = A) => File.Exists(Path.Combine(RobloxDeployment.VersionDirectory(version), file));
    private static void WriteFile(string path, string content) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, content); }
    private void Apply(string version = A) => Modifications.Apply(version, _state, _settings);

    private string Zip(params (string Name, string Content)[] files)
    {
        var path = Path.Combine(_dir, Guid.NewGuid() + ".zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, content) in files)
        {
            using var w = new StreamWriter(zip.CreateEntry(name).Open());
            w.Write(content);
        }
        return path;
    }

    private ModPack AddPack(params (string Name, string Content)[] files)
    {
        var pack = ModPacks.Import(Zip(files));
        _settings.Mods.Packs.Add(pack);
        return pack;
    }

    // --- import ---

    [Theory]
    [InlineData("content/textures/a.png")]
    [InlineData("My Pack/v2/content/textures/a.png")]
    [InlineData(@"My Pack\Content\textures\a.png")]
    [InlineData("./content/textures/a.png")]
    public void Finds_the_roblox_folder_inside_a_zip(string name)
    {
        var pack = ModPacks.Import(Zip((name, "mod"), ("My Pack/readme.txt", "hi"), ("__MACOSX/content/textures/a.png", "junk")));
        Assert.Equal(Tex, Assert.Single(ModPacks.Files(pack)), ignoreCase: true);
        Assert.Equal("mod", File.ReadAllText(Path.Combine(ModPacks.Folder(pack), Tex)));
    }

    [Theory]
    [InlineData("pack")] // contains nested\content
    [InlineData(@"pack\nested\content")]
    public void Imports_a_folder(string choose)
    {
        WriteFile(Path.Combine(_dir, @"pack\nested", Tex), "mod");
        Assert.Equal(Tex, Assert.Single(ModPacks.Files(ModPacks.Import(Path.Combine(_dir, choose)))));
    }

    [Fact]
    public void Only_asset_files_are_imported()
    {
        var pack = ModPacks.Import(Zip(("content/a.png", "x"), ("content/evil.exe", "x"), ("content/evil.dll", "x"), ("content/notes.json", "x"), ("RobloxPlayerBeta.exe", "x"),
            ("content/place.rbxl", "x"), ("ClientSettings/ClientAppSettings.json", "x"), ("content/ClientSettings/b.png", "x"), ("content/fonts/families/Arimo.json", "{}")));
        Assert.Equal([@"content\a.png", @"content\fonts\families\Arimo.json"], ModPacks.Files(pack).Order());
        Assert.Equal(2, Directory.GetFiles(ModPacks.Folder(pack), "*", SearchOption.AllDirectories).Length);
    }

    [Theory]
    [InlineData("../content/a.png")]
    [InlineData("content/../../../a.png")]
    [InlineData("content/./a.png")]
    [InlineData("/content/a.png")]
    [InlineData("//server/share/content/a.png")]
    [InlineData("C:/content/a.png")]
    [InlineData("content/a.png:stream.png")]
    [InlineData("content/NUL.png")]
    [InlineData("content/com1 .png")]
    [InlineData("content/dir./a.png")]
    [InlineData("content/dir /a.png")]
    public void Unsafe_paths_refuse_the_whole_pack(string name)
    {
        Refused(Zip(("content/good.png", "x"), (name, "x")), "unsafe path");
    }

    [Fact]
    public void Links_duplicates_crowds_and_empty_packs_are_refused()
    {
        var link = Path.Combine(_dir, "link.zip");
        using (var zip = ZipFile.Open(link, ZipArchiveMode.Create)) zip.CreateEntry("content/a.png").ExternalAttributes = unchecked((int)0xA1FF0000);
        Refused(link, "link");
        Refused(Zip(("content/a.png", "1"), ("CONTENT/A.png", "2")), "twice");
        Refused(Zip(Enumerable.Range(0, ModPacks.MaxFiles + 1).Select(i => ($"content/{i}.png", "")).ToArray()), "more than");
        Refused(Zip(("readme.txt", "x")), "No Roblox mod files");
        Refused(Zip(("Red/content/a.png", "x"), ("Blue/content/a.png", "x")), "several mods");
    }

    [Fact]
    public void Zip_bombs_are_refused()
    {
        var honest = Path.Combine(_dir, "big.zip");
        using (var zip = ZipFile.Open(honest, ZipArchiveMode.Create))
        using (var s = zip.CreateEntry("content/a.png", CompressionLevel.Fastest).Open())
            for (int i = 0; i <= ModPacks.MaxBytes >> 20; i++) s.Write(new byte[1 << 20]);
        Refused(honest, "larger than");

        // the same file, but it claims to unpack to 10 bytes
        var bytes = File.ReadAllBytes(honest);
        var real = BitConverter.GetBytes((uint)(ModPacks.MaxBytes + (1 << 20)));
        for (int at; (at = bytes.AsSpan().IndexOf(real)) >= 0;) BitConverter.GetBytes(10u).CopyTo(bytes, at);
        var liar = Path.Combine(_dir, "liar.zip");
        File.WriteAllBytes(liar, bytes);
        try { Assert.True(new FileInfo(Path.Combine(ModPacks.Folder(ModPacks.Import(liar)), @"content\a.png")).Length <= 10); }
        catch (InvalidDataException) { Assert.Empty(Directory.GetFileSystemEntries(Paths.ModPacks)); }
    }

    private static void Refused(string path, string reason)
    {
        Assert.Contains(reason, Assert.Throws<InvalidDataException>(() => ModPacks.Import(path)).Message);
        Assert.Empty(Directory.GetFileSystemEntries(Paths.ModPacks));
    }

    // --- order and conflicts ---

    [Fact]
    public void Later_enabled_pack_wins_and_conflicts_are_listed()
    {
        var one = AddPack(("content/textures/a.png", "one"), ("content/textures/extra.png", "one"));
        var two = AddPack(("Content/Textures/A.png", "two"));
        var clash = Assert.Single(ModPacks.Conflicts(_settings.Mods));
        Assert.Equal([one, two], clash.Packs);
        Apply();
        Assert.Equal("two", Get(Tex));
        Assert.Equal("one", Get(Extra));

        _settings.Mods.Packs.Reverse();
        Apply();
        Assert.Equal("one", Get(Tex));

        one.Enabled = false;
        Assert.Empty(ModPacks.Conflicts(_settings.Mods));
        Apply();
        Assert.Equal("two", Get(Tex));
        Assert.False(Exists(Extra));
    }

    [Fact]
    public void Loose_files_win_but_only_when_turned_on()
    {
        AddPack(("content/textures/a.png", "pack"));
        WriteFile(Path.Combine(Paths.Modifications, Tex), "loose");
        WriteFile(Path.Combine(Paths.Modifications, "RobloxPlayerBeta.exe"), "loose");
        WriteFile(Path.Combine(Paths.Modifications, @"ClientSettings\ClientAppSettings.json"), "loose");
        Apply();
        Assert.Equal("pack", Get(Tex));
        _settings.ApplyModifications = true;
        Apply();
        Assert.Equal("loose", Get(Tex));
        Assert.False(Exists("RobloxPlayerBeta.exe"));
        Assert.False(Exists(@"ClientSettings\ClientAppSettings.json"));
    }

    // --- restore ---

    [Fact]
    public void Originals_come_back_when_a_pack_is_removed()
    {
        var pack = AddPack(("content/textures/a.png", "mod"), ("content/textures/extra.png", "mod"));
        Apply(); Apply();
        Assert.Equal("mod", Get(Tex));
        _settings.Mods.Packs.Clear();
        _settings.Mods.Removed.Add(pack.Id);
        Apply();
        Assert.Equal("roblox", Get(Tex));
        Assert.False(Exists(Extra));
        Assert.False(Directory.Exists(ModPacks.Folder(pack)));
        Assert.False(_state.Reinstall);
    }

    [Fact]
    public void Each_version_keeps_its_own_originals()
    {
        Put(B, Tex, "roblox 2");
        AddPack(("content/textures/a.png", "mod"));
        Apply(A); Apply(B);
        Assert.Equal("mod", Get(Tex, B));
        _settings.Mods.Packs[0].Enabled = false;
        Apply(B);
        Assert.Equal("roblox 2", Get(Tex, B));
        Assert.Equal("mod", Get(Tex, A));
        Apply(A); // back to the older version
        Assert.Equal("roblox", Get(Tex, A));
    }

    [Fact]
    public void A_repaired_version_starts_clean()
    {
        AddPack(("content/textures/a.png", "mod"));
        Apply();
        Put(A + ".partial", Tex, "roblox again");
        RobloxDeployment.Swap(RobloxDeployment.VersionDirectory(A + ".partial"), RobloxDeployment.VersionDirectory(A));
        Apply();
        Assert.Equal("mod", Get(Tex));
        _settings.Mods.Packs.Clear();
        Apply();
        Assert.Equal("roblox again", Get(Tex));
    }

    [Fact]
    public void Files_from_version_0_2_are_taken_over()
    {
        Put(A, Tex, "old mod"); Put(A, Extra, "old mod");
        WriteFile(Path.Combine(Paths.ModBackups, A, Tex), "roblox");
        _state.AppliedModFiles = [Tex, Extra];
        Apply();
        Assert.Equal("roblox", Get(Tex));
        Assert.False(Exists(Extra));
        Assert.Empty(_state.AppliedModFiles);
    }

    [Fact]
    public void Open_files_are_left_alone_and_retried()
    {
        var target = Path.Combine(RobloxDeployment.VersionDirectory(A), Tex);
        AddPack(("content/textures/a.png", "mod"), ("content/textures/extra.png", "mod"));
        using (File.Open(target, FileMode.Open, FileAccess.Read, FileShare.Read)) Apply();
        Assert.Equal("roblox", Get(Tex));
        Assert.Equal("mod", Get(Extra));
        Apply();
        Assert.Equal("mod", Get(Tex));

        // identical content is not written again, and a blocked restore is not forgotten
        var time = File.GetLastWriteTimeUtc(target);
        using (File.Open(target, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Apply();
            _settings.Mods.Packs[0].Enabled = false;
            Apply();
        }
        Assert.Equal(time, File.GetLastWriteTimeUtc(target));
        Assert.Equal("mod", Get(Tex));
        Apply();
        Assert.Equal("roblox", Get(Tex));
    }

    [Fact]
    public void Lost_originals_ask_for_a_new_install()
    {
        AddPack(("content/textures/a.png", "mod"));
        Apply();
        Directory.Delete(Path.Combine(RobloxDeployment.VersionDirectory(A), @".mimistrap\originals"), true);
        _settings.Mods.Packs.Clear();
        Apply();
        Assert.True(Exists(Tex));
        Assert.True(_state.Reinstall);
    }

    // --- presets ---

    [Fact]
    public void Built_in_presets_replace_and_restore()
    {
        string[] files = [@"content\textures\Cursors\KeyboardMouse\ArrowCursor.png", @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png",
            @"content\sounds\action_footsteps_plastic.mp3", @"content\sounds\action_jump.mp3", @"content\sounds\action_get_up.mp3", @"content\sounds\action_falling.ogg",
            @"content\sounds\action_jump_land.mp3", @"content\sounds\action_swim.mp3", @"content\sounds\impact_water.mp3", @"ExtraContent\places\Mobile.rbxl"];
        foreach (var f in files) Put(A, f, "roblox");
        foreach (var cursor in new[] { "2006", "2013" })
        {
            ModPresets.Set(_settings.Mods, ModPresets.Cursor, cursor);
            ModPresets.Set(_settings.Mods, ModPresets.CharacterSounds, "old");
            ModPresets.Set(_settings.Mods, ModPresets.AvatarBackground, "old");
            Apply();
            Assert.All(files, f => Assert.NotEqual("roblox", Get(f)));
        }
        foreach (var slot in _settings.Mods.Presets.Keys.ToList()) ModPresets.Set(_settings.Mods, slot, null);
        Apply();
        Assert.All(files, f => Assert.Equal("roblox", Get(f)));
    }

    [Fact]
    public void Own_font_rewrites_families_from_the_originals()
    {
        const string arimo = @"content\fonts\families\Arimo.json", cjk = @"content\fonts\families\NotoSansCJKFallback.json", added = @"content\fonts\families\Added.json";
        const string json = """{"name":"Arimo","faces":[{"name":"Regular","weight":400,"assetId":"rbxasset://fonts/a.ttf"},{"name":"Bold","weight":700,"assetId":"rbxassetid://1"}]}""";
        Put(A, arimo, json); Put(A, cjk, json);
        AddPack(("content/fonts/families/Arimo.json", "not json"), ("content/fonts/families/Added.json", "{}"));
        Apply();
        ModPresets.Set(_settings.Mods, ModPresets.Font, ModPresets.AddFile(ModPresets.Font, Source("my.otf", "OTTO font")));
        Apply(); Apply();
        var family = JsonNode.Parse(Get(arimo))!;
        Assert.Equal("Arimo", (string?)family["name"]);
        Assert.All(family["faces"]!.AsArray(), f => Assert.Equal("rbxasset://fonts/CustomFont.ttf", (string?)f!["assetId"]));
        Assert.Equal("OTTO font", Get(@"content\fonts\CustomFont.ttf"));
        Assert.Equal(json, Get(cjk));
        Assert.Equal("{}", Get(added));

        var stored = _settings.Mods.Presets[ModPresets.Font];
        Assert.Equal("my.otf", ModPresets.DisplayName(stored));
        ModPresets.Set(_settings.Mods, ModPresets.Font, null);
        _settings.Mods.Packs.Clear();
        Apply();
        Assert.Equal(json, Get(arimo));
        Assert.False(Exists(@"content\fonts\CustomFont.ttf"));
        Assert.False(File.Exists(Path.Combine(Paths.PresetFiles, stored)));
    }

    [Fact]
    public void Own_files_are_checked_and_a_missing_one_means_default()
    {
        Assert.Throws<InvalidDataException>(() => ModPresets.AddFile(ModPresets.Cursor, Source("a.png", "no picture")));
        Assert.Throws<InvalidDataException>(() => ModPresets.AddFile(ModPresets.DeathSound, Source("a.ogg", "MZ")));
        Assert.Throws<InvalidDataException>(() => ModPresets.AddFile(ModPresets.Font, Source("a.ttf", "MZ")));
        Assert.Throws<InvalidDataException>(() => ModPresets.AddFile(ModPresets.Emoji, Source("a.ttf", "OTTO")));
        Assert.Throws<InvalidDataException>(() => ModPresets.AddFile(ModPresets.Sky("bk"), Source("a.png", "no picture")));

        var name = ModPresets.AddFile(ModPresets.DeathSound, Source("a.ogg", "OggS....\u0001vorbis"));
        ModPresets.Set(_settings.Mods, ModPresets.DeathSound, name);
        Apply();
        Assert.StartsWith("OggS", Get(@"content\sounds\oof.ogg"));
        File.Delete(Path.Combine(Paths.PresetFiles, name));
        Apply();
        Assert.Equal("roblox", Get(@"content\sounds\oof.ogg"));
        _settings.Mods.Presets[ModPresets.DeathSound] = @"..\Settings.json";
        WriteFile(Paths.SettingsFile, "private");
        Apply();
        Assert.Equal("roblox", Get(@"content\sounds\oof.ogg"));
    }

    [Fact]
    public void Another_file_of_roblox_can_take_the_place_of_one()
    {
        Put(A, @"content\sounds\ouch.ogg", "ouch");
        ModPresets.Set(_settings.Mods, ModPresets.DeathSound, "ouch");
        Apply();
        Assert.Equal("ouch", Get(@"content\sounds\oof.ogg"));

        const string logo = @"content\textures\ui\TopBar\coloredlogo.png", square = @"content\textures\ui\TopBar\iconBase.png", lines = @"content\textures\ui\Menu\Hamburger@2x.png";
        foreach (var f in new[] { logo, square, lines }) Put(A, f, "roblox");
        File.WriteAllBytes(Path.Combine(RobloxDeployment.VersionDirectory(A), lines), WideTopBarTests105.Hamburger());
        ModPresets.Set(_settings.Mods, ModPresets.TopBar, "2015");
        EnginePresets.All.Single(p => p.Id == "old-topbar").Set(_settings.FastFlags, 1);
        Apply();
        Assert.Contains("PNG", Get(logo));
        var fromLines = Get(logo);
        Assert.NotEqual("roblox", Get(square));
        ModPresets.Set(_settings.Mods, ModPresets.TopBar, null); // the bar of 2020 has the logo of 2021
        Apply();
        Assert.NotEqual(fromLines, Get(logo));
        Assert.Equal("roblox", Get(square));
        _settings.FastFlags.Clear();
        Apply();
        Assert.Equal("roblox", Get(logo));
    }

    private string Source(string name, string content) { var f = Path.Combine(_dir, name); File.WriteAllText(f, content); return f; }

    // --- sky ---

    [Fact]
    public void Sky_pictures_become_1024_dxt1_with_11_mips()
    {
        var png = Path.Combine(_dir, "my_up.png");
        // top half red, bottom half blue
        var pixels = new byte[64 * 32 * 3];
        for (int i = 0; i < pixels.Length; i += 3) pixels[i + (i < pixels.Length / 2 ? 2 : 0)] = 255;
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(64, 32, 96, 96, PixelFormats.Bgr24, null, pixels, 64 * 3)));
        using (var s = File.Create(png)) encoder.Save(s);

        ModPresets.Set(_settings.Mods, ModPresets.Sky("up"), ModPresets.AddFile(ModPresets.Sky("up"), png));
        Apply();
        var tex = File.ReadAllBytes(Path.Combine(RobloxDeployment.VersionDirectory(A), @"PlatformContent\pc\textures\sky\sky512_up.tex"));
        Assert.Equal(699192, tex.Length);
        int At(int o) => BinaryPrimitives.ReadInt32LittleEndian(tex.AsSpan(o));
        Assert.Equal("DDS ", Encoding.ASCII.GetString(tex, 0, 4));
        Assert.Equal((124, 0xA1007, 1024, 1024, 0x80000, 0, 11), (At(4), At(8), At(12), At(16), At(20), At(24), At(28)));
        Assert.Equal((32, 4, 0x401008), (At(76), At(80), At(108)));
        Assert.Equal("DXT1", Encoding.ASCII.GetString(tex, 84, 4));
        Assert.Equal(0xF800, BinaryPrimitives.ReadUInt16LittleEndian(tex.AsSpan(128)));       // first block red
        Assert.Equal(0x001F, BinaryPrimitives.ReadUInt16LittleEndian(tex.AsSpan(128 + 0x80000 - 8))); // last block blue
    }

    [Fact]
    public void A_block_uses_both_end_colours()
    {
        var px = new byte[4 * 4 * 4];
        for (int i = 0; i < 16; i++) for (int c = 0; c < 3; c++) px[i * 4 + c] = (byte)(i % 4 * 85); // 0, 1/3, 2/3, 1
        var dds = SkyTexture.Encode(px, 4);
        Assert.Equal(128 + 3 * 8, dds.Length);
        Assert.Equal([0xFF, 0xFF, 0, 0, 0x2D, 0x2D, 0x2D, 0x2D], dds[128..136]); // black = 1, dark = 3, light = 2, white = 0
    }

    // --- settings and pages ---

    [Fact]
    public void Damaged_mod_settings_are_repaired()
    {
        var s = Settings.Parse("""{"DiscordMode":"Off","Mods":{"Packs":[null,{"Id":"..\\..\\x"},{"Id":"0123456789abcdef0123456789abcdef","Name":null}],"Presets":{"cursor":null},"Removed":["gone",null]}}""");
        Assert.Equal("", Assert.Single(s.Mods.Packs).Name);
        Assert.Empty(s.Mods.Presets);
        Assert.Empty(s.Mods.Removed);
        Assert.NotNull(Settings.Parse("""{"DiscordMode":"Off","Mods":{"Packs":null,"Presets":null,"Removed":null}}""").Mods.Packs);
    }
}
