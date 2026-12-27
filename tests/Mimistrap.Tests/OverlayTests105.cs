using System.Text.Json.Nodes;
using Mimistrap.Core;
using Mimistrap.Views;
using Mimistrap.Views.Pages;

namespace Mimistrap.Tests;

public class OverlayTests105
{
    private const string Start = "2026-12-22T21:53:43.397Z,22.0,47ec,6 [FLog::SingleSurfaceApp] launchUGCGame: (stage:LuaApp).";
    private const string Found = "2026-12-22T21:53:43.882Z,22.4,4608,6 [FLog::Output] ! Joining game 'aaaaaaaa-0000-0000-0000-000000000000' place 189707 at 10.0.0.1";
    private const string Joined = "2026-12-22T21:53:44.082Z,23.1,586c,7 [FLog::Network] Replicator created: 0EB997C0";
    private const string Arrived = "2026-12-22T21:53:47.509Z,26.6,183c,7 [FLog::Network] Join snapshot timer: 0.123";
    private const string Lost = "2026-12-22T21:57:19.914Z,238.9,586c,7 [FLog::Network] Time to disconnect replication data: 0.1";
    private const string Leave = "2026-12-22T21:57:19.784Z,238.8,47ec,6 [FLog::SingleSurfaceApp] leaveUGCGameInternal";
    private const string Teleport = "2026-12-22T21:55:00.000Z,100.0,47ec,6 [FLog::UgcExperienceController] UgcExperienceController: doTeleport: joinScriptUrl x";

    private static string Follow(params string[] lines)
    {
        var seen = new List<string>();
        var w = new ActivityWatcher();
        w.JoinStarted += () => seen.Add("start");
        w.JoinFound += p => seen.Add("found " + p);
        w.JoinLoaded += () => seen.Add("loaded");
        w.JoinEnded += () => seen.Add("ended");
        foreach (var l in lines) w.HandleLine(l);
        return string.Join(", ", seen);
    }

    [Fact]
    public void Joining_screen_follows_the_log()
    {
        Assert.Equal("start, found 189707, loaded, ended, ended", Follow(Start, Found, Joined, Arrived, Leave, Lost));
        Assert.Equal("start, found 189707, ended", Follow(Start, Found, Lost)); // failed
        Assert.Equal("start, ended", Follow(Start, Leave)); // cancelled while waiting
        Assert.Equal("start, found 189707, loaded, loaded", Follow(Start, Found, Joined, Arrived, Teleport, Found, Lost, Joined, Arrived)); // games draw their own screen between two places
    }

    [Theory]
    [InlineData("roblox-player:1+launchmode:play+gameinfo:abc+placelauncherurl:https%3A%2F%2Fwww.roblox.com%2FGame%2FPlaceLauncher.ashx%3Frequest%3DRequestGame%26placeId%3D189707%26isPlayTogetherGame%3Dfalse", 189707L)]
    [InlineData("roblox://experiences/start?placeId=1818", 1818L)]
    [InlineData("roblox-player:1+launchmode:app", null)]
    [InlineData(null, null)]
    public void Game_is_read_from_launch_links(string? uri, long? place) => Assert.Equal(place, LaunchController.PlaceIn(uri));

    [Fact]
    public void Drawn_choices_are_not_files_and_the_old_flag_still_counts()
    {
        var s = new Settings();
        Assert.False(GameOverlay.IsNeeded(s));
        s.FastFlags[ModPresets.TiltFlag] = "False"; // chosen before 0.10.5
        Assert.Equal("2022", ModPresets.JoiningStyle(s));
        ModPresets.Set(s.Mods, ModPresets.Joining, "2018");
        ModPresets.Set(s.Mods, ModPresets.TopBar, "2015");
        Assert.Equal("2018", ModPresets.JoiningStyle(s));
        Assert.True(ModPresets.HasWideTopBar(s));
        Assert.True(SessionWatcher.IsNeeded(s));
        Assert.All(ModPresets.Files(s.Mods, [], _ => []).Keys, f => Assert.StartsWith(@"content\textures\ui\TopBar\", f)); // the bar's two pictures
        ModPresets.Set(s.Mods, ModPresets.TopBar, null);
        Assert.Empty(ModPresets.Files(s.Mods, [], _ => []));
        s.Mods.Presets[ModPresets.Joining] = "1999"; // from a newer or damaged file
        Assert.Null(ModPresets.JoiningStyle(s));
    }

    [Fact]
    public void Every_choice_has_a_picture()
    {
        foreach (var name in ModPresets.JoiningStyles.Select(s => "joining-" + s).Append("topbar-2015").Append("topbar-old").Append("joining-new"))
            Assert.NotNull(Pictures.Embedded(name));
    }
}
