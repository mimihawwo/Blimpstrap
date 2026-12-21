using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mimistrap.Core;

namespace Mimistrap.Tests;

public class FlagTests
{
    private static JsonObject Obj(string json) => JsonNode.Parse(json)!.AsObject();

    [Fact]
    public void Import_sorts_changes_and_keeps_types()
    {
        var current = Obj("""{"A":"1","B":"2","C":true}""");
        var i = FlagImport.Read("""{"A":"1","B":"3","C":false,"D":5,"E":{"x":1},"D":6}""", current);
        Assert.Equal(new[] { "A" }, i.Same);
        Assert.Equal(new[] { "B", "C" }, i.Changed.Keys.Order());
        Assert.Equal(new[] { "D" }, i.Added.Keys);
        Assert.Equal(new[] { "D" }, i.Duplicates);
        Assert.Equal(new[] { "E" }, i.Skipped);
        Assert.Equal("2", Flags.Text(current["B"])); // nothing applied yet
        i.ApplyTo(current);
        Assert.Equal(JsonValueKind.Number, current["D"]!.GetValueKind());
        Assert.Equal("6", Flags.Text(current["D"]));
        Assert.Equal(JsonValueKind.False, current["C"]!.GetValueKind());
    }

    [Theory]
    [InlineData("\"FFlagX\": \"True\",\n\"FFlagY\": \"1\",")]
    [InlineData("{ // note\n \"FFlagX\": \"True\", \"FFlagY\": \"1\", }")]
    [InlineData("\uFEFF{\"FFlagX\":\"True\",\"FFlagY\":\"1\"}")]
    public void Import_accepts_common_pasted_shapes(string text) => Assert.Equal(2, FlagImport.Read(text, new()).Added.Count);

    [Theory]
    [InlineData("hello")]
    [InlineData("[1,2]")]
    [InlineData("{\"A\":")]
    public void Import_rejects_other_text(string text) => Assert.Throws<FormatException>(() => FlagImport.Read(text, new()));

    [Fact]
    public void Export_reads_back_the_same()
    {
        var flags = Obj("""{"A":"1","B":true,"C":3}""");
        var back = new JsonObject();
        FlagImport.Read(Flags.Export(flags), back).ApplyTo(back);
        Assert.True(JsonNode.DeepEquals(flags, back));
    }

    [Fact]
    public void Finds_flags_of_other_launchers()
    {
        var root = Directory.CreateTempSubdirectory("mimi").FullName;
        try
        {
            Assert.Empty(OtherLaunchers.Find(root));
            var dir = Directory.CreateDirectory(Path.Combine(root, "Voidstrap", "Modifications", "ClientSettings")).FullName;
            File.WriteAllText(Path.Combine(dir, "ClientAppSettings.json"), "{}");
            Assert.Equal("Voidstrap", Assert.Single(OtherLaunchers.Find(root)).Name);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void Every_preset_option_round_trips_and_resets()
    {
        foreach (var p in EnginePresets.All)
        {
            var flags = Obj("""{"Mine":"1"}""");
            for (int o = p.Options.Length - 1; o >= 0; o--)
            {
                p.Set(flags, o);
                Assert.Equal(o, p.Current(flags));
            }
            Assert.Single(flags); // only the user's own flag is left
        }
    }

    [Fact]
    public void Preset_shows_nothing_selected_for_a_custom_value() =>
        Assert.Equal(-1, EnginePresets.All.First(p => p.Id == "msaa").Current(Obj("""{"FIntDebugForceMSAASamples":"8"}""")));

    [Fact]
    public void Allowlist_is_loaded_and_unsupported_presets_are_known()
    {
        Assert.Equal(18, FlagCatalog.All.Count());
        Assert.Equal(FlagStatus.Ignored, FlagCatalog.Status("FFlagDisablePostFx"));
        Assert.True(EnginePresets.All.First(p => p.Id == "texture").Supported);
        Assert.False(EnginePresets.All.First(p => p.Id == "fullscreen-title").Supported);
        Assert.All(EnginePresets.OlderPc, x => Assert.True(EnginePresets.All.First(p => p.Id == x.Id).Supported));
    }
}

public class ActivityTests
{
    private const string Job = "11111111-2222-3333-4444-555555555555";
    private const string Join = "x [FLog::Output] ! Joining game '" + Job + "' place 920587237 at 10.0.0.1";
    private const string Confirm = "x [FLog::Network] serverId: 10.0.0.1|5000";
    private const string Confirm2 = "x [FLog::Network] Replicator created: abc";
    private const string Leave = "x [FLog::Network] Time to disconnect replication data: 0.1";

    private static (List<GameSession> joined, Func<int> left) Run(params string[] lines)
    {
        var w = new ActivityWatcher();
        var joined = new List<GameSession>();
        int left = 0;
        w.GameJoined += joined.Add;
        w.GameLeft += () => left++;
        foreach (var l in lines) w.HandleLine(l);
        return (joined, () => left);
    }

    [Fact]
    public void Join_is_reported_once_whichever_confirmation_comes()
    {
        var (j, left) = Run(Join, Confirm, Confirm2, Leave, Leave);
        Assert.Equal(920587237, Assert.Single(j).PlaceId);
        Assert.Equal(1, left());
        Assert.Single(Run(Join, Confirm2).joined);
    }

    [Fact]
    public void Private_and_reserved_are_recognised_and_used_once()
    {
        var j = Run("[FLog::GameJoinLoadTime] Report game_join_loadtime: referral_page:RequestPrivateGame, x", Join, Confirm, Leave, Join, Confirm).joined;
        Assert.Equal(ServerType.Private, j[0].ServerType);
        Assert.Equal(ServerType.Unknown, j[1].ServerType);
        Assert.Equal(ServerType.Reserved, Run(Teleport, Join, Confirm).joined[0].ServerType);
    }

    private const string Teleport = "[FLog::UgcExperienceController] UgcExperienceController: doTeleport: joinScriptUrl a%22JoinTypeId\"%3a4%2c";
    private const string Exit = "x [FLog::SingleSurfaceApp] leaveUGCGameInternal";

    [Theory]
    [InlineData(Exit)]
    [InlineData(Leave)]
    public void Cancelled_join_does_not_count_later(string end) => Assert.Empty(Run(Join, end, Confirm).joined);

    [Fact]
    public void Teleport_stays_pending_until_the_next_join_or_a_real_exit()
    {
        var w = new ActivityWatcher();
        foreach (var l in new[] { Join, Confirm, Teleport, Leave, Leave }) w.HandleLine(l);
        Assert.True(w.JoinPending); // must not close Roblox, however slow the teleport is
        w.HandleLine(Join); w.HandleLine(Confirm);
        Assert.False(w.JoinPending);
        w.HandleLine(Exit);
        Assert.False(w.JoinPending);
    }
}
public class ShortcutTests
{
    [Theory]
    [InlineData("920587237", 920587237)]
    [InlineData("https://www.roblox.com/games/920587237/Adopt-Me", 920587237)]
    [InlineData("https://www.roblox.com/bg/games/920587237/x?privateServerLinkCode=123", 920587237)]
    [InlineData("roblox://experiences/start?placeId=920587237", 920587237)]
    [InlineData("https://example.com/920587237", null)]
    [InlineData("-5", null)]
    [InlineData("", null)]
    public void Reads_place_ids(string text, object? expected) =>
        Assert.Equal(expected is null ? null : Convert.ToInt64(expected), Shortcuts.ParsePlaceId(text));

    [Fact]
    public void Creates_a_shortcut_and_never_replaces_a_foreign_one()
    {
        var dir = Directory.CreateTempSubdirectory("mimi").FullName;
        try
        {
            var file = Shortcuts.Create(dir, "My: game", "-player", Path.Combine(dir, "x.ico"));
            Assert.EndsWith("My_ game.lnk", file);
            Shortcuts.Create(dir, "My: game", "-player", Path.Combine(dir, "x.ico")); // our own can be updated
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            dynamic other = shell.CreateShortcut(Path.Combine(dir, "Other.lnk"));
            other.TargetPath = Path.Combine(Environment.SystemDirectory, "notepad.exe");
            other.Save();
            Assert.Throws<IOException>(() => Shortcuts.Create(dir, "Other", "", ""));
        }
        finally { Directory.Delete(dir, true); }
    }
}

public class SettingsTests
{
    [Fact]
    public void Clone_is_independent_and_complete()
    {
        var s = new Settings { LoaderStyle = "x", CleanerDays = 7 };
        s.FastFlags["A"] = "1";
        var c = s.Clone();
        c.FastFlags["A"] = "2";
        Assert.Equal("1", Flags.Text(s.FastFlags["A"]));
        Assert.Equal(7, c.CleanerDays);
    }

    [Fact]
    public void Risky_and_background_features_are_off_by_default()
    {
        var s = new Settings();
        Assert.False(s.ApplyModifications);
        Assert.False(s.ExitOnLeave);
        Assert.Equal(0, s.CleanerDays);
        Assert.Equal("LIVE", s.Channel);
        Assert.Equal("Roblox", s.LoaderTitle);
    }

    [Fact]
    public void Custom_install_folder_is_always_our_own_subfolder()
    {
        var old = Paths.RobloxRoot;
        try { Paths.RobloxRoot = @"C:\Games\Roblox"; Assert.Equal(@"C:\Games\Roblox\Mimistrap\Versions", Paths.Versions); }
        finally { Paths.RobloxRoot = old; }
    }
}
