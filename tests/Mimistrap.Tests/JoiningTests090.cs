using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using Mimistrap.Core;
using Mimistrap.Views.Pages;

namespace Mimistrap.Tests;

public sealed class JoiningTests090 : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mimi").FullName;
    private readonly string? _root = Paths.RobloxRoot;

    public void Dispose() { Paths.RobloxRoot = _root; Directory.Delete(_dir, true); }

    [Fact]
    public void Old_menu_fonts_only_change_the_menu_font_and_lose_to_a_custom_one()
    {
        byte[] Family(string _) => Encoding.UTF8.GetBytes("""{"name":"Builder Sans","faces":[{"weight":300,"assetId":"a"},{"weight":400,"assetId":"a"},{"weight":700,"assetId":"a"},{"weight":800,"assetId":"a"}]}""");
        string[] Faces(string choice)
        {
            var mods = new ModSettings();
            mods.Presets[ModPresets.MenuFont] = choice;
            var file = Assert.Single(ModPresets.Files(mods, ["Arimo.json", "BuilderSans.json"], Family));
            Assert.Equal(@"content\fonts\families\BuilderSans.json", file.Key);
            return JsonNode.Parse(file.Value())!["faces"]!.AsArray().Select(f => ((string)f!["assetId"]!).Split('/')[^1]).ToArray();
        }
        Assert.Equal(["Montserrat-Regular.ttf", "Montserrat-Regular.ttf", "Montserrat-Bold.ttf", "Montserrat-Black.ttf"], Faces("2020"));
        Assert.Equal(["SourceSansPro-Light.ttf", "SourceSansPro-Regular.ttf", "SourceSansPro-Bold.ttf", "SourceSansPro-Bold.ttf"], Faces("2014"));
        var none = new ModSettings();
        none.Presets[ModPresets.MenuFont] = "2020";
        Assert.Empty(ModPresets.Files(none, ["Arimo.json"], Family)); // a client without that font
    }

    [Fact]
    public void Versions_from_before_the_mark_become_ours_once()
    {
        string At(string root, string version) => Directory.CreateDirectory(Path.Combine(root, "Versions", version)).FullName;
        var before = Paths.Base;
        try
        {
            Paths.Base = Path.Combine(_dir, "base");
            Paths.RobloxRoot = _dir;
            Paths.EnsureCreated();
            var own = Path.Combine(_dir, "Blimpstrap");
            var first = At(own, "version-0123456789abcdef");
            File.WriteAllText(Path.Combine(own, "Versions", Paths.VersionsMark), "");
            new State { InstalledVersionGuid = "version-0123456789abcdef" }.Save();
            Assert.Equal(Path.Combine(own, "Versions"), Paths.Versions); // nothing is moved
            RobloxDeployment.MarkOlderInstalls();
            var later = At(own, "version-aaaabbbbccccdddd");
            RobloxDeployment.MarkOlderInstalls();
            RobloxDeployment.RemoveAll(Paths.Versions);
            Assert.False(Directory.Exists(first));
            Assert.True(Directory.Exists(later));
        }
        finally { Paths.Base = before; }
    }

    [Fact]
    public void Ouch_replaces_the_death_sound_with_robloxs_own_file()
    {
        var mods = new ModSettings();
        ModPresets.Set(mods, ModPresets.DeathSound, "ouch");
        var file = Assert.Single(ModPresets.Files(mods, [], f => Encoding.UTF8.GetBytes(f)));
        Assert.Equal(@"content\sounds\oof.ogg", file.Key);
        Assert.Equal(@"content\sounds\ouch.ogg", Encoding.UTF8.GetString(file.Value()));
    }

    [Fact]
    public void Blimpstrap_goes_on_top_of_the_game_on_discord()
    {
        var name = "BlimpTest_" + Guid.NewGuid().ToString("N");
        Assert.Null(Beacon.Read(name));
        using (var b = new Beacon(name))
        {
            b.Set("Fast Flag Editor");
            b.Set("Mods");
            Assert.Equal("Mods", Beacon.Read(name));
        }
        Assert.Null(Beacon.Read(name));

        var game = new DiscordActivity("Roblox", Details: "DOORS", State: "by LSPLASH", LargePicture: "x");
        Assert.Same(game, DiscordPresence.WithEditor(game, null));
        Assert.Equal(game with { State = "Customizing Blimpstrap", SmallPicture = DiscordActivity.Logo, SmallText = "On the Mods page" }, DiscordPresence.WithEditor(game, "Mods"));
    }

    [Fact]
    public void Shader_speed_never_goes_below_a_smooth_picture()
    {
        Assert.Equal((72, 75, 266), Shaders.SpeedValues("Fast", 144));
        Assert.Equal((60, 75, 266), Shaders.SpeedValues("Fast", 60));
        Assert.Equal((0, 100, 392), Shaders.SpeedValues("Balanced", 144));
    }

    [Fact]
    public void Every_own_choice_has_a_picture_without_roblox()
    {
        foreach (var name in ModPresets.SkySides.Select(s => "sky-" + s).Concat(["emoji-roblox", "font-now", "font-2020", "font-2014"]))
            Assert.NotNull(Pictures.Embedded(name));
    }
}
