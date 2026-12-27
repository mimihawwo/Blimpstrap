using System.IO;
using System.Text.Json.Nodes;
using Mimistrap.Core;

namespace Mimistrap.Tests;

/// <summary>Fleasion, shaders, tool downloads and several Roblox windows. Nothing here goes online or starts a program.</summary>
public sealed class ExtrasTests : IDisposable
{
    private readonly string _oldBase = Paths.Base, _oldFleasion = Fleasion.SettingsFile;
    private readonly string _dir = Directory.CreateTempSubdirectory("mimi").FullName;

    public ExtrasTests()
    {
        Paths.Base = _dir;
        Paths.EnsureCreated();
        Fleasion.SettingsFile = Path.Combine(_dir, "FleasionNT", "settings.json");
    }

    public void Dispose() { Paths.Base = _oldBase; Fleasion.SettingsFile = _oldFleasion; Directory.Delete(_dir, true); }

    private static JsonObject Obj(string json) => JsonNode.Parse(json)!.AsObject();
    private JsonObject Saved() => Obj(File.ReadAllText(Fleasion.SettingsFile));

    [Fact]
    public void Release_skips_betas_other_files_and_files_without_a_hash()
    {
        const string json = """
        [
          {"tag_name":"beta","prerelease":true,"draft":false,"assets":[{"name":"App-1.exe","size":1,"digest":"sha256:aa","browser_download_url":"u0"}]},
          {"tag_name":"v3","prerelease":false,"draft":false,"assets":[{"name":"App-3.exe","size":1,"digest":null,"browser_download_url":"u1"}]},
          {"tag_name":"v2","prerelease":false,"draft":false,"assets":[{"name":"App.zip","size":1,"digest":"sha256:bb","browser_download_url":"u2"},{"name":"App-2.exe","size":7,"digest":"sha256:cc","browser_download_url":"u3"}]}
        ]
        """;
        Assert.Equal(new ToolRelease("v2", "u3", "cc", 7), ToolDownload.Pick(json, @"^App-\d\.exe$"));
        Assert.Null(ToolDownload.Pick(json, "nothing"));
    }

    [Fact]
    public void Fleasion_notice_is_read_from_its_page()
    {
        var (works, notice) = Fleasion.ReadNotice("> [!IMPORTANT]\n> Roblox has patched Fleasion, and it currently does not work. There is **no date**.\n\n# Fleasion\n\n## Use\n");
        Assert.False(works);
        Assert.Contains("no date", notice);
        Assert.DoesNotContain("**", notice);
        // trouble further down the page is about single cases, not about Fleasion as a whole
        Assert.True(Fleasion.ReadNotice("# Fleasion\nReplaces assets.\n\n## VPN\nThis does not work with some VPNs.\n").Works);
    }

    [Theory]
    [InlineData("Auto", true, true)]
    [InlineData("Auto", false, false)]
    [InlineData("Auto", null, false)]
    [InlineData("Always", false, true)]
    [InlineData("Off", true, false)]
    public void Fleasion_starts_only_when_wanted(string mode, bool? works, bool start) => Assert.Equal(start, Fleasion.ShouldStart(mode, works));

    [Fact]
    public void Only_blocked_flags_go_to_fleasion_and_its_own_settings_stay()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Fleasion.SettingsFile)!);
        File.WriteAllText(Fleasion.SettingsFile, """{"theme":"Dark","custom_fflags_enabled":false,"custom_fflags":{"FFlagTheirs":"1"}}""");

        var first = Fleasion.SyncFlags(Obj("""{"FFlagDisablePostFx":true,"FFlagDebugSkyGray":"True"}"""), Array.Empty<string>());
        Assert.Equal(new[] { "FFlagDisablePostFx" }, first); // the gray sky is accepted by Roblox itself
        Assert.Equal("Dark", (string?)Saved()["theme"]);
        Assert.True((bool)Saved()["custom_fflags_enabled"]!);
        Assert.Equal("True", (string?)Saved()["custom_fflags"]!["FFlagDisablePostFx"]);

        Assert.Empty(Fleasion.SyncFlags(Obj("{}"), first));
        var left = Saved()["custom_fflags"]!.AsObject();
        Assert.Equal("1", (string?)left["FFlagTheirs"]);
        Assert.Single(left);
    }

    [Fact]
    public void An_account_test_cannot_bring_the_new_menu_back()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Fleasion.SettingsFile)!);
        var written = Fleasion.SyncFlags(Obj("""{"FFlagPlayerListReskin4":"False","FFlagDisablePostFx":"True"}"""), Array.Empty<string>());
        Assert.Equal("False", (string?)Saved()["custom_fflags"]!["FFlagPlayerListReskin4_IXP"]);
        Assert.Equal(3, Saved()["custom_fflags"]!.AsObject().Count); // the other flag has no test

        Fleasion.SyncFlags(Obj("{}"), written);
        Assert.Empty(Saved()["custom_fflags"]!.AsObject());
    }

    [Fact]
    public void Fleasion_settings_are_not_created_or_replaced_without_need()
    {
        Assert.Empty(Fleasion.SyncFlags(Obj("""{"FFlagDebugSkyGray":"True"}"""), Array.Empty<string>()));
        Assert.False(File.Exists(Fleasion.SettingsFile));

        Directory.CreateDirectory(Path.GetDirectoryName(Fleasion.SettingsFile)!);
        File.WriteAllText(Fleasion.SettingsFile, "{ damaged");
        Assert.ThrowsAny<Exception>(() => Fleasion.SyncFlags(Obj("""{"FFlagX":"1"}"""), Array.Empty<string>()));
        Assert.Equal("{ damaged", File.ReadAllText(Fleasion.SettingsFile));
    }

    private void FleasionHas(string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Fleasion.SettingsFile)!);
        File.WriteAllText(Fleasion.SettingsFile, json);
    }

    [Theory]
    [InlineData("""{"FFlagX":true}""", "", true)] // new
    [InlineData("""{"FFlagOurs":false}""", "FFlagOurs", true)] // other value
    [InlineData("{}", "FFlagOurs", true)] // taken out
    [InlineData("""{"FFlagOurs":true}""", "FFlagOurs", false)]
    [InlineData("""{"FFlagOurs":true}""", "FFlagOurs,FFlagGone", false)] // someone already took the other one out in Fleasion
    [InlineData("{}", "FFlagGone", false)]
    [InlineData("""{"FFlagDebugSkyGray":"True"}""", "", false)] // Roblox accepts this one itself
    public void Fleasion_settings_are_only_written_when_a_flag_changed(string flags, string previous, bool expected)
    {
        const string before = """{"theme":"Dark","custom_fflags_enabled":true,"custom_fflags":{"FFlagTheirs":"1","FFlagOurs":"True"}}""";
        FleasionHas(before);
        Fleasion.SyncFlags(Obj(flags), previous.Split(',', StringSplitOptions.RemoveEmptyEntries), out var changed);
        Assert.Equal(expected, changed);
        Assert.Equal(expected, File.ReadAllText(Fleasion.SettingsFile) != before);
        Assert.Equal("1", (string?)Saved()["custom_fflags"]!["FFlagTheirs"]);
    }

    [Fact]
    public void Turning_fleasions_flags_back_on_counts_as_a_change()
    {
        FleasionHas("""{"custom_fflags_enabled":false,"custom_fflags":{"FFlagX":"1"}}""");
        Fleasion.SyncFlags(Obj("""{"FFlagX":"1"}"""), new[] { "FFlagX" }, out var changed);
        Assert.True(changed);
        Assert.True((bool)Saved()["custom_fflags_enabled"]!);
    }

    [Fact]
    public void Open_fleasion_gets_changed_flags_and_asks_for_a_restart_once()
    {
        FleasionHas("""{"custom_fflags_enabled":true,"custom_fflags":{"FFlagOld":"1"}}""");
        var state = new State { FleasionFlags = { "FFlagOld" } };
        var settings = new Settings { FastFlags = Obj("""{"FFlagNew":true}""") };

        Assert.True(Fleasion.UpdateRunning(settings, state));
        Assert.Equal(new[] { "FFlagNew" }, state.FleasionFlags);
        Assert.Equal("""{"FFlagNew":"True"}""", Saved()["custom_fflags"]!.ToJsonString());

        Assert.False(Fleasion.UpdateRunning(settings, state));
        Assert.Equal(new[] { "FFlagNew" }, state.FleasionFlags);
    }

    [Fact]
    public void Open_fleasion_with_unreadable_settings_does_not_stop_the_launch()
    {
        FleasionHas("{ damaged");
        var state = new State { FleasionFlags = { "FFlagOld" } };
        Assert.False(Fleasion.UpdateRunning(new Settings { FastFlags = Obj("""{"FFlagNew":true}""") }, state));
        Assert.Equal("{ damaged", File.ReadAllText(Fleasion.SettingsFile));
        Assert.Equal(new[] { "FFlagOld" }, state.FleasionFlags); // so the next launch still knows what to take out
    }

    [Fact]
    public void Shader_preset_is_checked_copied_and_remembered()
    {
        Directory.CreateDirectory(Shaders.Folder);
        var preset = Path.Combine(_dir, "мой вид.ini");
        File.WriteAllText(preset, "Techniques=Bloom@Bloom.fx\n[Bloom.fx]\nx=1\n");
        Shaders.Preset = Shaders.AddPreset(preset);
        Assert.Equal("мой вид.ini", Shaders.Preset);
        Assert.Equal("мой вид 2.ini", Shaders.AddPreset(preset)); // never replaces one that is already there
        Assert.Equal(2, Shaders.Presets().Count);

        var other = Path.Combine(_dir, "other.ini");
        File.WriteAllText(other, "[Settings]\na=1\n");
        Assert.Throws<InvalidDataException>(() => Shaders.AddPreset(other));
    }

    [Fact]
    public void Several_windows_share_the_lock_and_a_foreign_one_is_noticed()
    {
        var name = "mimi-test-" + Guid.NewGuid();
        using (var first = MultiInstance.TryHold(new[] { name }))
        {
            Assert.NotNull(first);
            using var second = MultiInstance.TryHold(new[] { name });
            Assert.NotNull(second);
        }
        // Roblox creates an event with this name; then the lock can't be taken any more
        using var roblox = new EventWaitHandle(false, EventResetMode.ManualReset, name);
        Assert.Null(MultiInstance.TryHold(new[] { name }));
    }

    [Fact]
    public void Unknown_fleasion_mode_falls_back() =>
        Assert.Equal("Off", Settings.Parse("""{"DiscordMode":"Off","FleasionMode":"x"}""").FleasionMode);

    [Fact]
    public void Shaders_load_only_used_effects_unless_the_user_chose_otherwise()
    {
        Assert.Equal("[GENERAL]\r\nSkipLoadingDisabledEffects=1\r\nPresetPath=.\\presets\\b.ini\r\n[INPUT]\r\nPresetPath=x",
            Shaders.OnlyUsedEffects("[GENERAL]\r\nPresetPath=a\r\n[INPUT]\r\nPresetPath=x", "b.ini"));
        const string chosen = "[GENERAL]\r\nSkipLoadingDisabledEffects=0\r\nPresetPath=a";
        Assert.Equal(chosen, Shaders.OnlyUsedEffects(chosen, ""));
        Assert.StartsWith("[GENERAL]\r\n", Shaders.OnlyUsedEffects("[INPUT]", "b.ini"));
    }

    [Fact]
    public void Release_page_gives_the_same_facts_as_the_api()
    {
        var hash = new string('a', 64);
        var html = $"<ul><li class=x><a href=\"/o/r/releases/download/v2/Other.zip\">x</a> sha256:{new string('b', 64)}</li><li class=x><a href=\"/o/r/releases/download/v2/Tool-2.exe\">x</a> sha256:{hash}</li></ul>";
        var r = ToolDownload.PickFromPage(html, "v2", @"^Tool-[\d.]+\.exe$");
        Assert.Equal(new ToolRelease("v2", "https://github.com/o/r/releases/download/v2/Tool-2.exe", hash, 0), r);
        Assert.Null(ToolDownload.PickFromPage(html, "v2", "^Missing$"));
    }

    [Fact]
    public void RoShade_presets_are_included_and_need_nothing_private()
    {
        var names = Shaders.RoShadePresets.ToList();
        Assert.Equal(8, names.Count);
        foreach (var name in names)
        {
            using var r = new StreamReader(typeof(Shaders).Assembly.GetManifestResourceStream("Shaders/" + name)!);
            var text = r.ReadToEnd();
            Assert.StartsWith("Techniques=", text);
            Assert.DoesNotContain("Vividity", text);
        }
    }

    [Theory]
    [InlineData(8, 0, 1912, 1072, true), InlineData(100, 100, 900, 700, false), InlineData(100, 700, 900, 1300, false), InlineData(0, 0, 1920, 1080, false), InlineData(0, 0, 1920, 1032, false)]
    public void Only_a_window_too_tall_for_the_screen_is_made_smaller(int left, int top, int right, int bottom, bool tooTall) =>
        Assert.Equal(tooTall, RobloxWindow.TooTall((left, top, right, bottom), (0, 0, 1920, 1080), 1032));

    [Theory]
    [InlineData(60, 60), InlineData(75, 75), InlineData(120, 60), InlineData(144, 72), InlineData(165, 82), InlineData(239, 80), InlineData(240, 80), InlineData(360, 90), InlineData(1, 60)]
    public void The_frame_limit_fits_the_screen(int screen, int limit) => Assert.Equal(limit, ShaderFrameLimit.ForScreen(screen));

    [Theory]
    [InlineData("240", 60, "60", "240"), InlineData("-1", 60, "60", "-1"), InlineData("60", 90, "60", "60"), InlineData("240", 0, "240", "240")]
    public void The_frame_rate_is_only_lowered_while_shaders_are_on(string own, int limit, string during, string after)
    {
        var old = RobloxSettings.Folder;
        RobloxSettings.Folder = Path.Combine(_dir, "Roblox");
        try
        {
            string Now() => RobloxSettings.Load().Get(RobloxSettings.FrameRate);
            Directory.CreateDirectory(Shaders.Folder);
            foreach (var f in new[] { "Unishade.exe", "dxgi.dll" }) File.WriteAllText(Path.Combine(Shaders.Folder, f), "");
            RobloxSettings.Set(RobloxSettings.FrameRate, own);
            var settings = new Settings { ShadersEnabled = true, ShadersFrameLimit = limit };
            ShaderFrameLimit.Apply(settings);
            Assert.Equal(during, Now());
            ShaderFrameLimit.Apply(settings); // the first session was cut off
            Assert.Equal(during, Now());
            ShaderFrameLimit.Restore();
            Assert.Equal(after, Now());

            ShaderFrameLimit.Apply(settings);
            RobloxSettings.Set(RobloxSettings.FrameRate, "165"); // changed in the game
            ShaderFrameLimit.Restore();
            Assert.Equal("165", Now());

            settings.ShadersEnabled = false;
            ShaderFrameLimit.Apply(settings);
            Assert.Equal("165", Now());
        }
        finally { RobloxSettings.Folder = old; }
    }

    [Fact]
    public void Presets_only_set_what_our_effects_have()
    {
        static string Text(string name) { using var r = new StreamReader(typeof(Shaders).Assembly.GetManifestResourceStream("Shaders/" + name)!); return r.ReadToEnd(); }
        foreach (var name in Shaders.RoShadePresets)
        {
            var text = Text(name);
            Assert.False(Shaders.IsOldPreset(name, System.Text.Encoding.UTF8.GetBytes(text)));
            string file = "";
            foreach (var line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.StartsWith("Techniques="))
                    foreach (var technique in line["Techniques=".Length..].Split(',').Select(t => t.Split('@')).Where(t => t[1].StartsWith("Blimp")))
                        Assert.Contains("technique " + technique[0] + " ", Text(technique[1]));
                else if (line.StartsWith('[')) file = line.Trim('[', ']');
                else if (file.StartsWith("Blimp")) Assert.Matches(@"(?m)^uniform \w+ " + line.Split('=')[0] + " ", Text(file));
            }
        }
    }

    [Fact]
    public void RoShade_style_replaces_only_the_style_part()
    {
        var ini = Shaders.WithRoShadeStyle("[GENERAL]\r\nA=1\r\n[STYLE]\r\nFont=x\r\n[SCREENSHOT]\r\nB=2\r\n");
        Assert.StartsWith("[GENERAL]\r\nA=1\r\n[SCREENSHOT]\r\nB=2\r\n", ini);
        Assert.DoesNotContain("Font=x", ini);
        Assert.Contains("\r\nButton=0.164706,0.443137,1.000000,0.440000\r\n", ini);
        Assert.Contains("\r\nFont=.\\roshade\\OpenSans-SemiBold.ttf\r\n", ini);
        Assert.DoesNotContain("TabActive=", ini); // the old name, which ReShade 6 no longer reads
        Assert.Equal(ini, Shaders.WithRoShadeStyle(ini));
    }

    [Fact]
    public void Backup_keeps_what_belongs_to_this_pc()
    {
        var other = new Settings { RobloxRoot = "X:\\", LoaderTitle = "Hi", Programs = { new Companion { Path = "evil.exe" } } };
        other.FlagProfiles.Add(new FlagProfile { Name = "Fast", Flags = "{\"A\":1}" });
        var mine = new Settings { RobloxRoot = "D:\\", TermsAccepted = true, Programs = { new Companion { Path = "mine.exe" } } };
        var s = mine.Restore(other.ToJson());
        Assert.Equal(("D:\\", "Hi", true, "mine.exe", "Fast"), (s.RobloxRoot, s.LoaderTitle, s.TermsAccepted, s.Programs.Single().Path, s.FlagProfiles.Single().Name));
        Assert.Throws<InvalidDataException>(() => mine.Restore("{}"));
        Assert.Throws<InvalidDataException>(() => mine.Restore("[1"));
    }

    [Fact]
    public void Damaged_new_settings_fall_back()
    {
        var s = Settings.Parse("{\"DiscordMode\":\"Off\",\"Priority\":\"Realtime\",\"Programs\":[null,{\"Path\":\"\"},{\"Path\":\"a.exe\",\"Arguments\":null}],\"FlagProfiles\":null}");
        Assert.Equal(("Normal", 1, "", 0), (s.Priority, s.Programs.Count, s.Programs[0].Arguments, s.FlagProfiles.Count));
    }

    [Fact]
    public void Chosen_folder_is_used_once_and_an_old_one_is_kept()
    {
        var dir = Directory.CreateTempSubdirectory("mimi").FullName;
        try
        {
            Assert.Equal(dir, Paths.HomeIn(dir));
            Assert.Equal(Path.Combine(dir, "Blimpstrap"), Paths.HomeIn(Path.Combine(dir, "Blimpstrap")));
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(dir, "Mimistrap", "Versions")).FullName, Paths.VersionsMark), "");
            Assert.Equal(Path.Combine(dir, "Mimistrap"), Paths.HomeIn(dir));
            Assert.False(new Settings().MultiInstance);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Chosen_folder_is_used_whatever_is_in_it()
    {
        var dir = Directory.CreateTempSubdirectory("mimi").FullName;
        string In(params string[] parts) => Directory.CreateDirectory(Path.Combine([dir, .. parts])).FullName;
        try
        {
            File.WriteAllText(Path.Combine(In("photos"), "holiday.jpg"), "");
            Assert.Equal(Path.Combine(dir, "photos"), Paths.HomeIn(Path.Combine(dir, "photos")));
            // another launcher's Roblox, or somebody's App folder
            In("other", "Versions", "version-0123456789abcdef");
            Assert.Equal(Path.Combine(dir, "other"), Paths.HomeIn(Path.Combine(dir, "other")));
            File.WriteAllText(Path.Combine(In("tool", "App"), "tool.exe"), "");
            Assert.Equal(Path.Combine(dir, "tool"), Paths.HomeIn(Path.Combine(dir, "tool")));
            // our own, recognised by its mark
            var ours = In("ours", "Versions");
            RobloxDeployment.Mark(In("ours", "Versions", "version-0123456789abcdef"));
            In("ours", "Versions", "version-aaaabbbbccccdddd"); // another launcher's
            File.WriteAllText(Path.Combine(ours, Paths.VersionsMark), "");
            Assert.Equal(Path.Combine(dir, "ours"), Paths.HomeIn(Path.Combine(dir, "ours")));
            // installed by 0.8.0 or older
            File.WriteAllText(Path.Combine(In("old", "Blimpstrap", "Versions"), Paths.VersionsMark), "");
            Assert.Equal(Path.Combine(dir, "old", "Blimpstrap"), Paths.HomeIn(Path.Combine(dir, "old")));
            Assert.Equal(@"Q:\", Paths.HomeIn(@"Q:\"));

            In("ours", "Versions", "my things");
            RobloxDeployment.RemoveAll(ours);
            Assert.Equal(["my things", "version-aaaabbbbccccdddd"], Directory.GetFileSystemEntries(ours).Select(Path.GetFileName).Order());
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Own_fleasion_file_must_be_a_program()
    {
        var file = Path.GetTempFileName();
        try { Assert.Throws<InvalidDataException>(() => Fleasion.UseOwn(file)); }
        finally { File.Delete(file); }
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Install_and_uninstall_touch_only_our_own_things(bool everything)
    {
        var oldDesktop = Shortcuts.Desktop; var oldStart = Shortcuts.StartMenu; var oldKey = Installation.RegistryKey; var oldBase = Paths.Base;
        var dir = Directory.CreateTempSubdirectory("mimi").FullName;
        string In(string name) => Directory.CreateDirectory(Path.Combine(dir, name)).FullName;
        try
        {
            Paths.Base = In("base"); Paths.RobloxRoot = In("games");
            Shortcuts.Desktop = In("desktop"); Shortcuts.StartMenu = In("start");
            Installation.RegistryKey = @"Software\BlimpstrapTest-" + Guid.NewGuid().ToString("N");
            Paths.EnsureCreated();
            var from = In("download");
            foreach (var f in new[] { "Blimpstrap.exe", "Blimpstrap.dll", "DiscordRPC.dll", "holiday.jpg" }) File.WriteAllText(Path.Combine(from, f), "x");
            // made before installing, so it points at the program that runs now
            var link = Shortcuts.Create(Shortcuts.Desktop, "Roblox", "-player", "x.ico");
            Assert.Throws<IOException>(() => Shortcuts.Create(Shortcuts.Desktop, "Roblox", "", "x.ico"));

            Installation.Install(from);
            Assert.True(Installation.IsInstalled);
            Assert.False(File.Exists(Path.Combine(Paths.App, "holiday.jpg")));
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Installation.RegistryKey))
                Assert.Equal($"\"{Paths.InstalledExe}\" --uninstall", key!.GetValue("UninstallString"));
            Assert.Equal("-player", Shortcuts.Ours().Single().Arguments);
            Assert.Equal(Path.Combine(dir, "games", "App"), Paths.App);

            // another folder: the program moves there, and nothing of it stays behind
            var before = Paths.App;
            Paths.RobloxRoot = In("other");
            Installation.Install(from);
            Assert.Equal(Path.Combine(dir, "other", "App"), Paths.App);
            Assert.False(Directory.Exists(before));
            Assert.Equal("-player", Shortcuts.Ours().Single().Arguments);
            Paths.AppFolder = null;
            Installation.Locate(); // a new start
            Assert.Equal(Path.Combine(dir, "other", "App"), Paths.App);
            Paths.RobloxRoot = Path.Combine(dir, "games");
            Installation.Install(from);

            // an update while one of the files is open changes nothing, also not the files before it
            foreach (var f in new[] { "Blimpstrap.exe", "Blimpstrap.dll", "DiscordRPC.dll" }) File.WriteAllText(Path.Combine(from, f), "new");
            using (File.Open(Path.Combine(Paths.App, "DiscordRPC.dll"), FileMode.Open, FileAccess.Read, FileShare.Read)) Assert.ThrowsAny<IOException>(() => Installation.Install(from));
            Assert.All(Directory.GetFiles(Paths.App), f => Assert.Equal("x", File.ReadAllText(f)));
            Installation.Install(from);
            Assert.All(Directory.GetFiles(Paths.App), f => Assert.Equal("new", File.ReadAllText(f)));
            // the new program is a single file: the other files of the old one go, and nothing else
            File.WriteAllText(Path.Combine(Paths.App, "mine.txt"), "new");
            foreach (var f in new[] { "Blimpstrap.dll", "DiscordRPC.dll" }) File.Delete(Path.Combine(from, f));
            Installation.Install(from);
            Assert.Equal(["Blimpstrap.exe", "mine.txt"], Directory.GetFiles(Paths.App).Select(Path.GetFileName).Order());
            File.Delete(Path.Combine(Paths.App, "mine.txt"));
            // BLIMP_OLDEXE: a real older Blimpstrap.exe
            if (Environment.GetEnvironmentVariable("BLIMP_OLDEXE") is { Length: > 0 } older)
            {
                File.Copy(older, Paths.InstalledExe, true);
                Assert.Equal("0.10.0", Installation.OlderInstalled()?.ToString(3));
            }

            // things that belong to someone else, next to ours
            File.WriteAllText(Path.Combine(Shortcuts.Desktop, "Other.lnk"), "");
            File.WriteAllText(Path.Combine(Paths.RobloxRoot!, "mine.txt"), "");
            using (RobloxDeployment.LockAsync(default).Result) RobloxDeployment.Mark(Directory.CreateDirectory(Path.Combine(Paths.Versions, "version-0123456789abcdef")).FullName);
            File.WriteAllText(Paths.SettingsFile, "{}");
            File.WriteAllText(Path.Combine(Paths.Modifications, "a.png"), "");

            Assert.Empty(Installation.Uninstall(everything));
            Assert.False(File.Exists(link));
            Assert.True(File.Exists(Path.Combine(Shortcuts.Desktop, "Other.lnk")));
            Assert.True(File.Exists(Path.Combine(dir, "games", "mine.txt")));
            Assert.False(Directory.Exists(Path.Combine(dir, "games", "Versions")));
            Assert.Equal(!everything, File.Exists(Paths.SettingsFile));
            Assert.Equal(!everything, File.Exists(Path.Combine(Paths.Modifications, "a.png")));
            Assert.Null(Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Installation.RegistryKey));

            // the last step, after the program has closed: only its own files go
            var app = Paths.App;
            Assert.True(File.Exists(Path.Combine(app, "Blimpstrap.exe")));
            if (everything) File.WriteAllText(Path.Combine(app, "keep.txt"), "");
            File.Delete(Path.Combine(dir, "games", "mine.txt"));
            Installation.RemoveProgramAfterExit(everything);
            for (int i = 0; i < 100 && (File.Exists(Path.Combine(app, "Blimpstrap.exe")) || (!everything && Directory.Exists(app))); i++) Thread.Sleep(100);
            Thread.Sleep(500);
            Assert.False(File.Exists(Path.Combine(app, "Blimpstrap.exe")));
            Assert.Equal(everything, File.Exists(Path.Combine(app, "keep.txt")));
            Assert.True(Directory.Exists(Path.Combine(dir, "games"))); // the user's folder stays, even empty
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(Installation.RegistryKey, false);
            (Shortcuts.Desktop, Shortcuts.StartMenu, Installation.RegistryKey, Paths.Base, Paths.RobloxRoot, Paths.AppFolder) = (oldDesktop, oldStart, oldKey, oldBase, null, null);
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Link_commands_and_installed_fonts_are_read()
    {
        Assert.Equal(@"C:\Games\a b\Fishstrap.exe", ProtocolHandler.Program("\"C:\\Games\\a b\\Fishstrap.exe\" -player \"%1\""));
        Assert.Equal(@"C:\x.exe", ProtocolHandler.Program(@"C:\x.exe %1"));
        Assert.Null(ProtocolHandler.Program(""));
        var arial = InstalledFonts.GetAsync().Result.First(f => f.Name == "Arial");
        Assert.True(File.Exists(arial.File));
        Assert.NotNull(InstalledFonts.FromFile(arial.File));
    }

    [Fact]
    public void Roblox_settings_change_one_value_and_keep_the_rest()
    {
        var old = RobloxSettings.Folder;
        RobloxSettings.Folder = Path.Combine(_dir, "Roblox");
        try
        {
            // no file yet: defaults are shown, and the first change makes a file with only that value
            Assert.Equal("-1", RobloxSettings.Load().Get(RobloxSettings.FrameRate));
            RobloxSettings.Set(RobloxSettings.FrameRate, "144");
            Assert.EndsWith("GlobalBasicSettings_13.xml", RobloxSettings.FilePath);
            Assert.Equal("144", RobloxSettings.Load().Get(RobloxSettings.FrameRate));
            Assert.DoesNotContain("SavedQualityLevel", File.ReadAllText(RobloxSettings.FilePath));
            Assert.False(RobloxSettings.HasBackup);

            // the highest number is the one Roblox uses; Studio's file is not ours
            const string original = "<roblox version=\"4\">\n\t<Item class=\"UserGameSettings\" referent=\"R\">\n\t\t<Properties>\n\t\t\t<int name=\"FramerateCap\">60</int>\n\t\t\t<string name=\"Other\">a &amp; b</string>\n\t\t</Properties>\n\t</Item>\n</roblox>";
            var file = Path.Combine(RobloxSettings.Folder, "GlobalBasicSettings_14.xml");
            File.WriteAllText(file, original);
            File.WriteAllText(Path.Combine(RobloxSettings.Folder, "GlobalBasicSettings_99_Studio.xml"), "x");
            RobloxSettings.Locked = true;
            RobloxSettings.Set(RobloxSettings.FrameRate, "0"); // would break Roblox's renderer
            RobloxSettings.Set(RobloxSettings.Volume, 0.35);
            RobloxSettings.Set(RobloxSettings.ReducedMotion, true);
            var now = RobloxSettings.Load();
            Assert.Equal("-1", now.Get(RobloxSettings.FrameRate));
            Assert.Equal(0.35, now.Number(RobloxSettings.Volume));
            Assert.True(now.On(RobloxSettings.ReducedMotion));
            Assert.True(RobloxSettings.Locked);
            Assert.Contains("\t\t\t<string name=\"Other\">a &amp; b</string>", File.ReadAllText(file));
            Assert.Equal(3, Directory.GetFiles(RobloxSettings.Folder).Length); // no leftovers

            RobloxSettings.RestoreOriginal();
            Assert.Equal(original, File.ReadAllText(file));
            Assert.True(RobloxSettings.Locked);
            RobloxSettings.Locked = false;

            // a file in another shape is left alone
            File.WriteAllText(file, "<roblox/>");
            Assert.Throws<InvalidDataException>(() => RobloxSettings.Set(RobloxSettings.Volume, 1));
            Assert.Equal("<roblox/>", File.ReadAllText(file));
        }
        finally { RobloxSettings.Folder = old; }
    }
}
