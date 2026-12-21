using System.IO;
using Mimistrap.Core;

namespace Mimistrap.Tests;

/// <summary>The version manager of 0.10.0. All files live in a temporary folder.</summary>
public sealed class VersionsTests100 : IDisposable
{
    private readonly string _oldBase = Paths.Base;
    private readonly string _dir = Directory.CreateTempSubdirectory("mimi").FullName;
    private const string A = "version-aaaaaaaaaaaaaaaa", B = "version-bbbbbbbbbbbbbbbb", C = "version-cccccccccccccccc";

    public VersionsTests100() { Paths.Base = _dir; Paths.RobloxRoot = null; Paths.EnsureCreated(); }
    public void Dispose() { Paths.Base = _oldBase; Paths.RobloxRoot = null; Directory.Delete(_dir, true); }

    private static string Put(string id)
    {
        var d = Directory.CreateDirectory(RobloxDeployment.VersionDirectory(id)).FullName;
        File.WriteAllText(Path.Combine(d, "RobloxPlayerBeta.exe"), "x");
        RobloxDeployment.Mark(d);
        return d;
    }

    [Theory]
    [InlineData("version-c1f9d027352b4852", "version-c1f9d027352b4852")]
    [InlineData(" https://rdd.weao.gg/?channel=LIVE&binaryType=WindowsPlayer&version=version-C1F9D027352B4852&x=1", "version-c1f9d027352b4852")]
    [InlineData("version-c1f9d027352b48521", null)]
    [InlineData("version-hidden", null)]
    [InlineData("0.751.0.7511602", null)]
    public void A_build_is_found_in_a_name_or_link(string text, string? id) => Assert.Equal(id, Builds.FindId(text));

    [Fact]
    public void Both_lists_become_one()
    {
        var history = $"New WindowsPlayer version-0000000000000000 at 4/1/2023 1:00:00 PM, file version: 0, 569, 3, 5690486, git hash: x ...\r\n"
            + $"New Studio64 {C} at 3/11/2026 2:06:34 PM, file version: 0, 712, 0, 1, git hash: x ...\r\n"
            + $"New WindowsPlayer {A} at 3/11/2026 2:06:34 PM, file version: 0, 712, 0, 7120919, git hash: x ...\r\n"
            + "New WindowsPlayer version-hidden at 12/18/2026 4:16:11 PM, file version: 0, 751, 0, 7511602, git hash: x ...\r\n"
            + "New WindowsPlayer version-hidden at 12/18/2026 4:16:48 PM, file version: 0, 751, 0, 7511602, git hash: x ...\r\n";
        var archive = "{\"7511602\":{\"clientVersion\":\"" + B + "\",\"majorRev\":0,\"version\":751,\"patch\":0,\"changeList\":7511602},"
            + "\"1\":{\"clientVersion\":\"../../evil\",\"majorRev\":0,\"version\":752,\"patch\":0,\"changeList\":1}}";
        var all = Builds.Merge(history, archive, []);
        Assert.Equal([B, A], all.Select(b => b.Id));
        Assert.Equal(("0.751.0.7511602", new DateTime(2026, 12, 18, 16, 16, 11)), (all[0].Version, all[0].Date));
        Assert.Equal([B, A], Builds.Merge("", "not json", all).Select(b => b.Id)); // both sources down: what is known stays
    }

    [Fact]
    public void Picked_builds_stay_and_old_automatic_ones_go()
    {
        var (a, b, c) = (Put(A), Put(B), Put(C));
        RobloxDeployment.Keep(B);
        RobloxDeployment.Cleanup(A, null);
        Assert.Equal((true, true, false), (Directory.Exists(a), Directory.Exists(b), Directory.Exists(c)));
        Assert.Equal([A, B], Builds.Installed().Select(x => x.Id).Order());
        RobloxDeployment.Remove(B);
        Assert.False(Directory.Exists(b));
        Assert.False(Directory.Exists(b + ".old"));
    }

    [Fact]
    public void An_update_shows_only_what_is_new()
    {
        var all = Mimistrap.Views.Pages.ChangelogPage.Versions;
        Assert.Equal(Installation.Mine.ToString(3), all[0].Version);
        Assert.Equal(["0.10.1", "0.10.0"], Mimistrap.Views.UpdateWindow.News(new Version(0, 9, 1, 0)).Select(v => v.Version).TakeLast(2));
        Assert.Empty(Mimistrap.Views.UpdateWindow.News(Installation.Mine));
    }

    [Theory]
    [InlineData("v0.11.0", true), InlineData("0.10.3", true), InlineData("v1.0", true)]
    [InlineData("v0.10.2", false), InlineData("v0.9.9", false), InlineData("nightly", false), InlineData("", false)]
    public void Only_a_higher_release_is_an_update(string tag, bool newer) => Assert.Equal(newer, SelfUpdate.IsNewer(tag, new Version(0, 10, 2, 0)));

    [Theory]
    [InlineData(false, 1), InlineData(true, 5)]
    public async Task After_an_update_roblox_always_starts_once(bool broken, int attempts)
    {
        int tried = 0;
        var started = new List<string[]>();
        await SelfUpdate.FinishAsync("v0.11.0", int.MaxValue, "roblox-player:1+a:b", () => { tried++; if (broken) throw new IOException("in use"); }, started.Add);
        Assert.Equal(attempts, tried);
        Assert.Equal(["roblox-player:1+a:b", SelfUpdate.SkipArgument], Assert.Single(started)); // the same launch, and it doesn't update again
        Assert.Equal(broken ? "v0.11.0" : null, State.Load().FailedUpdate);
    }

    [Fact]
    public async Task Only_the_installed_program_updates_before_a_launch() // this one isn't
    {
        Assert.False(await SelfUpdate.BeforeLaunchAsync(new Settings(), "-player", _ => Assert.Fail(), _ => { }, default));
    }

    [Theory]
    [InlineData("{}", "Auto"), InlineData("{\"CheckForUpdates\":true}", "Auto"), InlineData("{\"CheckForUpdates\":false}", "Off")]
    [InlineData("{\"CheckForUpdates\":false,\"Updates\":\"Ask\"}", "Ask"), InlineData("{\"Updates\":\"x\"}", "Auto")]
    public void The_update_choice_of_0_10_2_is_kept(string json, string expected) => Assert.Equal(expected, Settings.Parse(json).Updates);

    [Theory]
    [InlineData("\"C:\\a b\\Voidstrap.exe\" -player \"%1\"", "C:\\a b\\Voidstrap.exe"), InlineData("\"C:\\here.exe\" \"%1\"", null)]
    [InlineData(null, ""), InlineData("C:\\Program Files\\x.exe %1", null), InlineData("rundll32.exe x", null)]
    public void A_deleted_launcher_is_noticed(string? command, string? missing) => Assert.Equal(missing, ProtocolHandler.MissingIn(command, f => f == @"C:\here.exe"));

    [Fact]
    public void Remove_leaves_what_blimpstrap_did_not_install()
    {
        var a = Put(A);
        File.Delete(Path.Combine(a, ".blimpstrap"));
        RobloxDeployment.Remove(A);
        Assert.True(Directory.Exists(a));
        Assert.Empty(Builds.Installed());
    }

    [Fact]
    public async Task The_chosen_build_starts_without_asking_for_updates()
    {
        Put(A); Put(B);
        var state = new State { InstalledVersionGuid = B, InstalledVersion = "2" }; // as 0.9.1 left it
        state.Save();
        ClientVersion? shown = null;
        var launcher = new Launcher(new Settings { RobloxVersion = A });
        launcher.BuildFound += v => shown = v;
        Assert.Equal(A, await launcher.PrepareAsync(default));
        Assert.Equal(A, shown!.VersionGuid);
        Assert.Equal((A, B), (State.Load().InstalledVersionGuid, State.Load().NewestVersionGuid));
    }

    [Fact]
    public void A_damaged_choice_means_the_newest_and_a_backup_does_not_change_it()
    {
        Assert.Null(Settings.Parse("{\"RobloxVersion\":\"..\\\\x\"}").RobloxVersion);
        Assert.Equal(A, Settings.Parse(new Settings { RobloxVersion = A }.ToJson()).RobloxVersion);
        Assert.Equal(A, new Settings { RobloxVersion = A }.Restore(new Settings { RobloxVersion = B }.ToJson()).RobloxVersion);
    }

    /// <summary>Downloads an older build for real. Only with BLIMP_ONLINE.</summary>
    [Fact]
    public async Task An_older_build_installs_from_roblox()
    {
        if (Environment.GetEnvironmentVariable("BLIMP_ONLINE") is not { Length: > 0 }) return;
        var all = await Builds.LoadAsync();
        Assert.True(all.Count > 150);
        Assert.False(await Builds.ExistsAsync("version-08c4cfa3d43c47ef"));
        var old = all.Last(b => b.Version.StartsWith("0.740."));
        Assert.Equal(old.Id, await new Launcher(new Settings { RobloxVersion = old.Id }).PrepareAsync(default));
        var here = Assert.Single(Builds.Installed());
        Assert.Equal(old, here);
    }
}
