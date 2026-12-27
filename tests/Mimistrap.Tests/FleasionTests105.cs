using System.IO;
using System.Text.Json.Nodes;
using Mimistrap.Core;

namespace Mimistrap.Tests;

/// <summary>Blimpstrap's own way to run Fleasion: only after the warning, without a window, and paused after a kick.</summary>
public sealed class FleasionTests105 : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("fleasion").FullName;
    private readonly string _before = Fleasion.SettingsFile;
    public FleasionTests105() => Fleasion.SettingsFile = Path.Combine(_folder, "settings.json");
    public void Dispose() { Fleasion.SettingsFile = _before; Directory.Delete(_folder, true); }

    [Fact]
    public void It_is_off_until_the_player_accepted_the_warning()
    {
        Assert.False(Fleasion.IsOn(new Settings()));
        Assert.False(Fleasion.IsOn(new Settings { FleasionMode = "Auto" })); // what 0.10.4 saved for everyone
        Assert.True(Fleasion.IsOn(new Settings { FleasionMode = "Auto", FleasionAccepted = true }));
        Assert.False(Fleasion.IsOn(new Settings { FleasionMode = "Off", FleasionAccepted = true }));
    }

    [Fact]
    public void A_backup_from_someone_else_cannot_accept_the_warning()
    {
        var theirs = new Settings { FleasionMode = "Auto", FleasionAccepted = true }.ToJson();
        Assert.False(Fleasion.IsOn(new Settings().Restore(theirs)));
    }

    [Fact]
    public void Only_blimpstraps_version_starts_without_a_window()
    {
        Assert.Equal("offscreen", Fleasion.StartInfo(hidden: true).Environment["QT_QPA_PLATFORM"]);
        Assert.False(Fleasion.StartInfo(hidden: false).Environment.TryGetValue("QT_QPA_PLATFORM", out var v) && v == "offscreen");
        Assert.Equal("Blimpstrap", Settings.Parse("""{"DiscordMode":"Off","FleasionVersion":"x"}""").FleasionVersion);
    }

    [Theory]
    [InlineData("""{"custom_fflags_enabled":true,"custom_fflags":{"FFlagX":"True"}}""", true)]
    [InlineData("""{"custom_fflags_enabled":false,"custom_fflags":{"FFlagX":"True"}}""", false)]
    [InlineData("""{"custom_fflags_enabled":true,"custom_fflags":{}}""", false)]
    [InlineData("""{"enabled_configs":["My skins"]}""", true)]
    [InlineData("{}", false)]
    public void The_hidden_one_only_starts_when_it_has_something_to_do(string json, bool expected)
    {
        File.WriteAllText(Fleasion.SettingsFile, json);
        Assert.Equal(expected, Fleasion.SetUpHidden());
    }

    [Fact]
    public void The_hidden_one_gets_the_mode_that_needs_no_administrator()
    {
        File.WriteAllText(Fleasion.SettingsFile, """{"theme":"Dark","proxy_mode":"hosts","proxy_features_enabled":false}""");
        Fleasion.SetUpHidden();
        var now = JsonNode.Parse(File.ReadAllText(Fleasion.SettingsFile))!;
        Assert.Equal("env", (string?)now["proxy_mode"]);
        Assert.True((bool)now["proxy_features_enabled"]!);
        Assert.Equal("Dark", (string?)now["theme"]);
    }

    private static EnginePreset Menu(string id) => EnginePresets.All.Single(p => p.Id == id);

    [Fact]
    public void Turning_one_old_menu_off_leaves_the_flags_another_one_needs()
    {
        var flags = new JsonObject();
        Menu("old-menu").Set(flags, 1);
        Menu("old-topbar").Set(flags, 1);
        Menu("old-menu").Set(flags, 0);
        Assert.Equal((0, 1), (Menu("old-menu").Current(flags), Menu("old-topbar").Current(flags)));
        Assert.True(flags.ContainsKey("FFlagEnableSideSheet10")); // both use it
        Assert.False(flags.ContainsKey("FFlagTopBarRefactor2")); // only the menu did
        Assert.True(EnginePresets.Sets(flags, "FFlagEnableSideSheet10"));
        Menu("old-topbar").Set(flags, 0);
        Assert.Empty(flags);
    }

    [Fact]
    public void Old_menus_saved_by_an_earlier_version_get_their_missing_flags_once()
    {
        const string old = """{"DiscordMode":"Off","FastFlags":{"Mine":"1","FIntNewInGameMenuPercentRollout3":"100","FFlagEnableInGameMenuChrome":"False","FFlagTopBarRefactor2":"False","FFlagPlayerListReskin4":"False","FFlagExpChatNewInputBar4":"False","FFlagExpChatNewInputBarDictation":"False","FFlagLuaAppEnableSduiHomePage3":"False","FFlagEnableFlyoutSidePanel15":"False","FFlagLuaAppMoveProfileIntoTopBar":"False","FFlagLuaAppMoveProfileIntoTopBarIXP":"False"}}""";
        var s = Settings.Parse(old);
        foreach (var id in new[] { "old-menu", "old-topbar", "old-leaderboard", "old-chatbar", "old-home" }) Assert.Equal(1, Menu(id).Current(s.FastFlags));
        Assert.All(new[] { "Mine", "FFlagTopBarRefactor2", "FFlagEnableSideSheet10", "FFlagPlayerListTwoTabsOnLegacy", "FFlagExpChatDictation3", "FIntFlyoutTestVariantRollout12" }, n => Assert.True(s.FastFlags.ContainsKey(n), n));
        Assert.False(s.FastFlags.ContainsKey("FFlagExpChatNewInputBarDictation"));
        s.FastFlags.Remove("FFlagExpChatDictation3"); // taken out by hand later
        Assert.False(Settings.Parse(s.ToJson()).FastFlags.ContainsKey("FFlagExpChatDictation3"));
    }

    [Fact]
    public void The_side_menu_hides_the_top_bar_that_would_take_its_clicks()
    {
        var s = Settings.Parse("""{"MenuFlags":3,"FastFlags":{"FIntNewInGameMenuPercentRollout3":"100","FIntEducationalPopupDisplayMaxCount":"0"}}"""); // from the first build of 0.10.5
        Assert.Equal("False", (string?)s.FastFlags["FFlagTopBarSignalizeMenuOpen"]);
        Assert.Equal("False", (string?)s.FastFlags["FFlagCoreUiMigrateUIBloxToFoundation3"]);
        Assert.False(s.FastFlags.ContainsKey("FIntEducationalPopupDisplayMaxCount")); // the question before closing is wanted
        Assert.Equal(1, Menu("old-menu").Current(s.FastFlags));
        Menu("old-menu").Set(s.FastFlags, 0);
        Assert.Empty(s.FastFlags);
    }

    [Theory] // lines from Fleasion 2.5.1
    [InlineData("[TLS] Live TLS splice transport ready; awaiting routed application traffic to verify decryption\n[TLS] Live TLS splice decrypted application traffic for clientsettingscdn.roblox.com; HTTP interception is active", true)]
    [InlineData("[TLS] Live TLS splice transport ready; awaiting routed application traffic to verify decryption\n[TLS] Live TLS splice decrypted application traffic for assetdelivery.roblox.com; HTTP interception is active", false)]
    [InlineData("a later version that writes something else", null)]
    public void Its_log_tells_whether_the_flags_arrive(string log, bool? expected) => Assert.Equal(expected, Fleasion.Reached(log));

    [Fact]
    public void A_pause_ends_with_an_update_of_either_side()
    {
        var pause = new FleasionPause { Roblox = "version-a", Fleasion = "v2.5.1" };
        Assert.True(pause.Covers("version-a", "v2.5.1"));
        Assert.False(pause.Covers("version-b", "v2.5.1"));
        Assert.False(pause.Covers("version-a", "v2.5.2"));
    }

    [Theory]
    [InlineData("2026-12-27T06:42:37.496Z,1.0,1,6 [FLog::Network] Client has been disconnected with reason: You have been kicked by server. Please close and rejoin another game", true)] // from a real kick
    [InlineData("2026-12-27T06:42:37.496Z,1.0,1,6 [FLog::Network] Disconnect reason received: 268", true)]
    [InlineData("2026-12-27T06:42:37.496Z,1.0,1,6 [FLog::Network] Disconnect reason received: 267", false)] // the game's own kick
    [InlineData("2026-12-27T06:42:37.496Z,1.0,1,6 [FLog::Network] Client has been disconnected with reason: Please don't stand on the cake", false)]
    [InlineData("2026-12-27T06:42:37.496Z,1.0,1,6 [FLog::Output] You have been kicked by server.", false)] // a game can write this itself
    public void Kicks_by_roblox_are_told_from_kicks_by_a_game(string line, bool expected)
    {
        var watcher = new ActivityWatcher();
        var kicked = false;
        watcher.Kicked += () => kicked = true;
        watcher.HandleLine(line);
        Assert.Equal(expected, kicked);
    }
}
