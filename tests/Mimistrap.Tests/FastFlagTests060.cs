using System.Text.Json.Nodes;
using Mimistrap.Core;

namespace Mimistrap.Tests;

public class FastFlagTests060
{
    [Fact]
    public void Flags_stay_saved_but_unused_when_they_are_off()
    {
        var s = new Settings { ManageFastFlags = false };
        s.FastFlags["FFlagA"] = "True";
        Assert.Empty(s.ActiveFastFlags);
        var again = Settings.Parse(s.ToJson());
        Assert.Single(again.FastFlags);
        again.ManageFastFlags = true;
        Assert.Single(again.ActiveFastFlags);
    }

    private const string Level = "DFIntDebugFRMQualityLevelOverride";
    private static readonly EnginePreset Quality = EnginePresets.All.First(p => p.Id == "quality");

    [Fact]
    public void Quality_slider_has_21_levels_and_writes_only_its_flag()
    {
        Assert.True(Quality.IsSlider);
        Assert.False(Quality.IsSwitch);
        Assert.Equal(22, Quality.Options.Length);
        var flags = new JsonObject();
        for (int level = 1; level <= 21; level++)
        {
            Quality.Set(flags, level);
            Assert.Equal($"{level}", Flags.Text(Assert.Single(flags).Value));
            Assert.True(flags.ContainsKey(Level));
            Assert.Equal(level, Quality.Current(flags));
        }
        Quality.Set(flags, 0);
        Assert.Empty(flags);
    }

    [Theory]
    [InlineData("22")]
    [InlineData("0")]
    public void Quality_outside_the_slider_counts_as_set_by_hand(string value)
    {
        var flags = new JsonObject { [Level] = value };
        Assert.Equal(-1, Quality.Current(flags));
        Assert.False(EnginePresets.Sets(flags, Level)); // so the editor shows it without "Show preset flags"
    }

    [Fact]
    public void Older_pc_uses_the_lowest_level()
    {
        var flags = new JsonObject();
        foreach (var (id, option) in EnginePresets.OlderPc) EnginePresets.All.First(p => p.Id == id).Set(flags, option);
        Assert.Equal("1", Flags.Text(flags[Level]));
        Assert.Equal("1", Flags.Text(flags["FIntDebugForceMSAASamples"]));
    }

    [Theory]
    [InlineData("FFlagDebugSkyGray", "True")]
    [InlineData("DFFlagDisableDPIScale", "false")]
    [InlineData("DFIntDebugFRMQualityLevelOverride", "-1")]
    [InlineData("FStringSomething", "any text; really")]
    [InlineData("FLogNetwork", "7")]
    [InlineData("FFlagSomething_PlaceFilter", "True;1818;2753915549")]
    [InlineData("FIntSomething_PlaceFilter", ";1818")]
    [InlineData("FStringSomething_DataCenterFilter", "a;12")]
    public void Good_flags_are_accepted(string name, string value) => Assert.Null(Flags.Problem(name, value));

    [Theory]
    [InlineData("", "")]
    [InlineData("DebugSkyGray", "True")]
    [InlineData("FFlagDebug SkyGray", "True")]
    [InlineData("FFlagDebugSkyGray", "1")]
    [InlineData("DFIntDebugFRMQualityLevelOverride", "high")]
    [InlineData("DFIntDebugFRMQualityLevelOverride", "")]
    [InlineData("FFlagSomething_PlaceFilter", "True")]
    [InlineData("FFlagSomething_PlaceFilter", "maybe;1818")]
    [InlineData("FIntSomething_PlaceFilter", "5;here")]
    public void Bad_flags_get_a_reason(string name, string value) => Assert.NotNull(Flags.Problem(name, value));

    [Fact]
    public void Every_preset_writes_flags_the_editor_would_accept() =>
        Assert.All(EnginePresets.All.SelectMany(p => p.Options).SelectMany(o => o.Flags), f => Assert.Null(Flags.Problem(f.Key, f.Value)));
}
