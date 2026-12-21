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
    public void Fleasion_settings_are_not_created_or_replaced_without_need()
    {
        Assert.Empty(Fleasion.SyncFlags(Obj("""{"FFlagDebugSkyGray":"True"}"""), Array.Empty<string>()));
        Assert.False(File.Exists(Fleasion.SettingsFile));

        Directory.CreateDirectory(Path.GetDirectoryName(Fleasion.SettingsFile)!);
        File.WriteAllText(Fleasion.SettingsFile, "{ damaged");
        Assert.ThrowsAny<Exception>(() => Fleasion.SyncFlags(Obj("""{"FFlagX":"1"}"""), Array.Empty<string>()));
        Assert.Equal("{ damaged", File.ReadAllText(Fleasion.SettingsFile));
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
        Assert.Equal("Auto", Settings.Parse("""{"DiscordMode":"Off","FleasionMode":"x"}""").FleasionMode);

    [Fact]
    public void Shaders_load_only_used_effects_unless_the_user_chose_otherwise()
    {
        Assert.Equal("[GENERAL]\r\nSkipLoadingDisabledEffects=1\r\nPresetPath=.\\presets\\b.ini\r\n[INPUT]\r\nPresetPath=x",
            Shaders.OnlyUsedEffects("[GENERAL]\r\nPresetPath=a\r\n[INPUT]\r\nPresetPath=x", "b.ini"));
        const string chosen = "[GENERAL]\r\nSkipLoadingDisabledEffects=0\r\nPresetPath=a";
        Assert.Equal(chosen, Shaders.OnlyUsedEffects(chosen, ""));
        Assert.StartsWith("[GENERAL]\r\n", Shaders.OnlyUsedEffects("[INPUT]", "b.ini"));
    }
}
