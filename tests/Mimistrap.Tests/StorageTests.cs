using System.IO;
using System.Text.Json;
using Mimistrap.Core;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Mimistrap.Tests;

/// <summary>Problems found in review. All files live in a temporary folder.</summary>
public sealed class StorageTests : IDisposable
{
    private readonly string _oldBase = Paths.Base;
    private readonly string _dir = Directory.CreateTempSubdirectory("mimi").FullName;

    public StorageTests() { Paths.Base = _dir; Paths.RobloxRoot = null; Paths.EnsureCreated(); }
    public void Dispose() { Paths.Base = _oldBase; Paths.RobloxRoot = null; Directory.Delete(_dir, true); }

    private string Version(string name, string content = "x")
    {
        var d = Directory.CreateDirectory(Path.Combine(Paths.Versions, name)).FullName;
        File.WriteAllText(Path.Combine(d, "a.txt"), content);
        File.WriteAllText(Path.Combine(d, "RobloxPlayerBeta.exe"), content);
        return d;
    }

    private const string A = "version-aaaaaaaaaaaaaaaa", B = "version-bbbbbbbbbbbbbbbb";

    [Fact]
    public void Cleanup_removes_only_old_versions_it_owns()
    {
        var keep = Version(A); var old = Version(B); var partial = Version(B + ".partial"); var other = Version("unrelated");
        RobloxDeployment.Cleanup(A);
        Assert.True(Directory.Exists(old)); // it could be another launcher's
        RobloxDeployment.Mark(old);
        RobloxDeployment.Cleanup(A);
        Assert.True(Directory.Exists(keep));
        Assert.True(Directory.Exists(other));
        Assert.False(Directory.Exists(old));
        Assert.False(Directory.Exists(partial));
    }

    [Fact]
    public async Task Cleanup_waits_for_a_running_install_and_leaves_open_folders_whole()
    {
        var old = Version(B);
        RobloxDeployment.Mark(old);
        using (await RobloxDeployment.LockAsync(default)) RobloxDeployment.Cleanup(A);
        Assert.True(Directory.Exists(old));
        using (File.Open(Path.Combine(old, "RobloxPlayerBeta.exe"), FileMode.Open, FileAccess.Read, FileShare.Read)) RobloxDeployment.Cleanup(A);
        Assert.True(File.Exists(Path.Combine(old, "a.txt")));
    }

    [Fact]
    public async Task Install_lock_is_exclusive_and_can_be_cancelled()
    {
        using var first = await RobloxDeployment.LockAsync(default);
        using var cts = new CancellationTokenSource(500);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RobloxDeployment.LockAsync(cts.Token));
    }

    [Fact]
    public void Repair_swap_is_all_or_nothing()
    {
        var target = Version(A, "old"); var staging = Version(A + ".partial", "new");
        using (File.Open(Path.Combine(target, "RobloxPlayerBeta.exe"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.ThrowsAny<IOException>(() => RobloxDeployment.Swap(staging, target));
        Assert.Equal("old", File.ReadAllText(Path.Combine(target, "a.txt")));
        Assert.Equal("old", File.ReadAllText(Path.Combine(target, "RobloxPlayerBeta.exe")));
        RobloxDeployment.Swap(staging, target);
        Assert.Equal("new", File.ReadAllText(Path.Combine(target, "a.txt")));
        Assert.False(Directory.Exists(target + ".old"));
    }

    [Theory]
    [InlineData("""{"DiscordRpcEnabled":false,"DiscordAppId":"1","ApplyModifications":true}""", "Off")]
    [InlineData("""{"DiscordRpcEnabled":true,"ShowMimistrapBranding":true}""", "Mimistrap")]
    [InlineData("""{"DiscordRpcEnabled":true}""", "Roblox")]
    [InlineData("""{"DiscordMode":"Off"}""", "Off")]
    public void Old_discord_choices_are_kept(string json, string mode)
    {
        var s = Settings.Parse(json);
        Assert.Equal(mode, s.DiscordMode);
        Assert.False(s.ApplyModifications);
    }

    [Fact]
    public void Missing_and_duplicate_values_are_repaired()
    {
        var s = Settings.Parse("""{"DiscordMode":"Roblox","FastFlags":{"A":"1","A":"2"},"DiscordAppId":null,"LoaderTitle":null,"Mods":null}""");
        Assert.Equal("2", Flags.Text(s.FastFlags["A"]));
        Assert.NotNull(s.DiscordAppId);
        Assert.NotNull(s.Mods);
        Assert.Empty(Settings.Parse("""{"FastFlags":null}""").FastFlags);
        s.ToJson();
    }

    [Fact]
    public void Damaged_settings_are_kept_and_replaced_by_defaults()
    {
        File.WriteAllText(Paths.SettingsFile, "{ not json");
        Assert.Equal("Roblox", Settings.Load().DiscordMode);
        Assert.Single(Directory.GetFiles(_dir, "Settings.damaged-*.json"));
    }

    [Fact]
    public void Settings_save_and_load_even_when_the_old_drive_is_gone()
    {
        Paths.RobloxRoot = @"Q:\missing";
        new Settings { CleanerDays = 7 }.Save();
        Assert.Null(Paths.RobloxRoot);
        Assert.Equal(7, Settings.Load().CleanerDays);
    }

    [Fact]
    public void Huge_numbers_do_not_break_saving()
    {
        var s = new Settings();
        s.FastFlags["A"] = Flags.Retype(System.Text.Json.Nodes.JsonValue.Create(5), "1e500");
        Assert.Contains("1e500", s.ToJson());
    }

    [Fact]
    public void History_forgets_old_games_on_disk_and_never_stores_the_server()
    {
        File.WriteAllText(Paths.HistoryFile, JsonSerializer.Serialize(new[] { new HistoryEntry(1, "Old", DateTime.UtcNow.AddDays(-6)) }));
        Assert.Empty(History.Load());
        Assert.False(File.Exists(Paths.HistoryFile));
        History.Add(new GameSession(2, "11111111-2222-3333-4444-555555555555", ServerType.Private, DateTime.UtcNow), "New");
        Assert.Equal("New", Assert.Single(History.Load()).Name);
        Assert.DoesNotContain("11111111", File.ReadAllText(Paths.HistoryFile));
    }

    [Fact]
    public void Cleaner_deletes_only_what_was_confirmed()
    {
        string Old(string n) { var f = Path.Combine(Paths.Logs, n); File.WriteAllText(f, "x"); File.SetLastWriteTime(f, DateTime.Now.AddDays(-9)); return f; }
        var s = new Settings { CleanerDays = 7 };
        var a = Old("a.log"); var fresh = Path.Combine(Paths.Logs, "fresh.log"); File.WriteAllText(fresh, "x");
        var list = Cleaner.Find(s);
        var b = Old("b.log");
        Assert.Equal(1, Cleaner.Run(s, list).files);
        Assert.False(File.Exists(a)); Assert.True(File.Exists(b)); Assert.True(File.Exists(fresh));
    }
}
