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

    [Theory]
    [InlineData("roblox-player:1+launchmode:play+gameinfo:abc+placelauncherurl:https%3A%2F%2Fwww.roblox.com%2FGame%2FPlaceLauncher.ashx%3Frequest%3DRequestGame%26placeId%3D189707%26isPlayTogetherGame%3Dfalse", 189707L)]
    [InlineData("roblox://experiences/start?placeId=1818", 1818L)]
    [InlineData("roblox-player:1+launchmode:app", null)]
    [InlineData(null, null)]
    public void Game_is_read_from_launch_links(string? uri, long? place) => Assert.Equal(place, LaunchController.PlaceIn(uri));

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
    public void Roblox_moves_out_of_the_extra_folder()
    {
        string In(params string[] parts) => Directory.CreateDirectory(Path.Combine([_dir, .. parts])).FullName;
        var versions = In("Blimpstrap", "Versions");
        In("Blimpstrap", "Versions", "version-0123456789abcdef");
        Paths.RobloxRoot = _dir;
        Installation.LeaveExtraFolder();
        Assert.True(Directory.Exists(versions)); // not marked as ours
        File.WriteAllText(Path.Combine(versions, Paths.VersionsMark), "");
        Assert.Equal(versions, Paths.Versions);
        Installation.LeaveExtraFolder();
        Assert.Equal(Path.Combine(_dir, "Versions"), Paths.Versions);
        Assert.True(Directory.Exists(Path.Combine(_dir, "Versions", "version-0123456789abcdef")));
    }

    [Fact]
    public void Every_own_choice_has_a_picture_without_roblox()
    {
        foreach (var name in ModPresets.SkySides.Select(s => "sky-" + s).Concat(["emoji-roblox", "font-now", "font-2020", "font-2014"]))
            Assert.NotNull(Pictures.Embedded(name));
    }
}
