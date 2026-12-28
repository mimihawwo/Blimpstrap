using System.IO;
using Mimistrap.Core;

namespace Mimistrap.Tests;

public sealed class BlimpShadeTests : IDisposable
{
    private readonly string _oldBase = Paths.Base;
    private readonly string _dir = Directory.CreateTempSubdirectory("blimpshade").FullName;

    public BlimpShadeTests()
    {
        Paths.Base = _dir;
        Paths.EnsureCreated();
    }

    public void Dispose() { Paths.Base = _oldBase; Directory.Delete(_dir, true); }

    [Fact]
    public void BlimpShade_installs_real_roshade_assets_and_keeps_presets()
    {
        var settings = new Settings { ShadersVersion = "Mimi", BlimpShadeMenuKey = "Home", BlimpShadeSwitchKey = "Ctrl+F8" };
        BlimpShade.Install(settings);

        Assert.True(BlimpShade.IsInstalled);
        Assert.True(File.Exists(Path.Combine(BlimpShade.Folder, "BlimpShadeLoader.exe")));
        Assert.True(File.Exists(Path.Combine(BlimpShade.Folder, "BlimpShadeRuntime.dll")));
        Assert.True(File.Exists(Path.Combine(BlimpShade.Folder, "BlimpShadeReShadeRuntime.dll")));
        Assert.True(File.Exists(Path.Combine(BlimpShade.Folder, "reshade-shaders", "Shaders", "RoShade", "NGLighting.fx")));
        Assert.True(File.Exists(Path.Combine(BlimpShade.Folder, "reshade-shaders", "Shaders", "qUINT", "qUINT_ssr.fx")));
        Assert.True(File.Exists(Path.Combine(BlimpShade.Folder, "reshade-shaders", "Shaders", "iMMERSE", "MartysMods_MXAO.fx")));
        Assert.True(File.Exists(Path.Combine(BlimpShade.Folder, "reshade-shaders", "Textures", "RoShade", "BlueNoise-64frames128x128.png")));
        Assert.Contains("RoShade Depth Glossy.ini", BlimpShade.Presets());
        Assert.Contains("RoShade Depth Cinematic.ini", BlimpShade.Presets());
        Assert.Contains("RoShade Very Glossy.ini", BlimpShade.Presets());
        Assert.Contains("Zeal Ultra.ini", BlimpShade.Presets());
        Assert.DoesNotContain("RoShade Depth Glossy (no Vividity).ini", BlimpShade.Presets());
        Assert.DoesNotContain("RoShade Depth Cinematic (no Vividity).ini", BlimpShade.Presets());
        Assert.DoesNotContain("Original Very Glossy.ini", BlimpShade.Presets());
        Assert.DoesNotContain("Older RoShade High.ini", BlimpShade.Presets());
        Assert.Equal(12, BlimpShade.Presets().Count);
        Assert.Contains("SSR@qUINT_ssr.fx", File.ReadAllText(Path.Combine(BlimpShade.PresetFolder, "RoShade Very Glossy.ini")));
        Assert.Contains("MXAO@qUINT_mxao.fx", File.ReadAllText(Path.Combine(BlimpShade.PresetFolder, "RoShade Glossy.ini")));

        var ini = File.ReadAllText(Path.Combine(BlimpShade.Folder, "ReShade.ini"));
        Assert.Contains("KeyOverlay=36,0,0,0", ini);
        Assert.Contains("KeyEffects=119,1,0,0", ini);
        Assert.Contains("PreprocessorDefinitions=RESHADE_DEPTH_INPUT_IS_REVERSED=1", ini);
        Assert.Contains(@"PresetPath=.\presets\RoShade Very Glossy.ini", ini);
        Assert.Contains(@"EffectSearchPaths=.\reshade-shaders\Shaders\**", ini);

        // A preset edited in ReShade's menu is never replaced by a repair.
        var edited = Path.Combine(BlimpShade.PresetFolder, "RoShade High.ini");
        File.WriteAllText(edited, "mine");
        settings.BlimpShadeSwitchKey = "End";
        BlimpShade.Install(settings);
        Assert.Equal("mine", File.ReadAllText(edited));
        Assert.Contains("KeyEffects=35,0,0,0", File.ReadAllText(Path.Combine(BlimpShade.Folder, "ReShade.ini")));

        // An older install whose bundle predates the glossy preset revision is brought up to date once,
        // and its retired duplicate presets are removed.
        var veryGlossy = Path.Combine(BlimpShade.PresetFolder, "RoShade Very Glossy.ini");
        File.WriteAllText(veryGlossy, "old simplified preset");
        var retired = Path.Combine(BlimpShade.PresetFolder, "Original Very Glossy.ini");
        File.WriteAllText(retired, "old duplicate");
        File.Delete(Path.Combine(BlimpShade.PresetFolder, ".preset-revision"));
        BlimpShade.Configure(settings);
        Assert.Contains("SSR@qUINT_ssr.fx", File.ReadAllText(veryGlossy));
        Assert.False(File.Exists(retired));

        BlimpShade.Uninstall();
        Assert.False(BlimpShade.IsInstalled);
        Assert.True(File.Exists(edited));
    }

    [Theory]
    [InlineData("Home", "36,0,0,0")]
    [InlineData("Ctrl+F8", "119,1,0,0")]
    [InlineData("Ctrl+Home", "36,1,0,0")]
    [InlineData("End", "35,0,0,0")]
    public void Keys_are_written_in_reshade_format(string key, string expected) => Assert.Equal(expected, BlimpShade.KeyData(key));

    [Fact]
    public void ReShade_ini_edit_keeps_other_sections()
    {
        const string before = "[GENERAL]\r\nA=1\r\n[INPUT]\r\nKeyOverlay=1\r\nKeyScreenshot=2\r\n[STYLE]\r\nFont=x\r\n";
        var after = BlimpShade.SetIniValue(before, "INPUT", "KeyOverlay", "36,0,0,0");
        Assert.Contains("[GENERAL]\r\nA=1\r\n", after);
        Assert.Contains("KeyOverlay=36,0,0,0\r\nKeyScreenshot=2\r\n", after);
        Assert.Contains("[STYLE]\r\nFont=x\r\n", after);
    }

    [Fact]
    public void Patched_Roblox_is_switched_off_after_an_update_and_needs_confirming_again()
    {
        var settings = new Settings { ShadersVersion = "Mimi", ShadersPatched = true };
        var state = new State();
        string first = "version-old";
        Assert.True(BlimpShade.ConfirmPatchedForLaunch(settings, state, first));
        Assert.Equal(first, state.BlimpShadePatchedVersion);
        Assert.True(BlimpShade.ConfirmPatchedForLaunch(settings, state, first));

        string next = "version-new";
        Assert.False(BlimpShade.ConfirmPatchedForLaunch(settings, state, next));
        Assert.False(settings.ShadersPatched);
        var saved = Settings.Load();
        Assert.False(saved.ShadersPatched);
        Assert.False(BlimpShade.ConfirmPatchedForLaunch(settings, state, next));

        // Confirming again accepts the new build.
        settings.ShadersPatched = true;
        state.BlimpShadePatchedVersion = null;
        Assert.True(BlimpShade.ConfirmPatchedForLaunch(settings, state, next));
        Assert.Equal(next, state.BlimpShadePatchedVersion);
    }

    [Fact]
    public void Launch_flags_turn_msaa_off_while_blimpshade_is_active_without_changing_saved_choice()
    {
        var settings = new Settings { ShadersVersion = "Mimi", ShadersEnabled = true, ShadersPatched = true };
        settings.FastFlags["FIntDebugForceMSAASamples"] = "2";
        // Create the sentinel files in the temp folder so this test runs even while Roblox is open.
        Directory.CreateDirectory(Path.Combine(BlimpShade.Folder, "reshade-shaders", "Shaders"));
        foreach (var f in new[] { "BlimpShadeLoader.exe", "BlimpShadeRuntime.dll", "BlimpShadeReShadeRuntime.dll", "ReShade.ini" })
            File.WriteAllText(Path.Combine(BlimpShade.Folder, f), "");

        Assert.Equal("1", settings.LaunchFastFlags()["FIntDebugForceMSAASamples"]?.ToString());
        Assert.Equal("2", settings.FastFlags["FIntDebugForceMSAASamples"]?.ToString());

        settings.ShadersEnabled = false;
        Assert.Equal("2", settings.LaunchFastFlags()["FIntDebugForceMSAASamples"]?.ToString());
    }

    [Fact]
    public void Configure_keeps_keybinds_changed_inside_reshade()
    {
        var settings = new Settings { ShadersVersion = "Mimi", BlimpShadeMenuKey = "Home", BlimpShadeSwitchKey = "Ctrl+F8" };
        Directory.CreateDirectory(BlimpShade.Folder);
        Directory.CreateDirectory(BlimpShade.PresetFolder);
        File.WriteAllText(Path.Combine(BlimpShade.PresetFolder, ".preset-revision"), "4");
        var iniPath = Path.Combine(BlimpShade.Folder, "ReShade.ini");
        File.WriteAllText(iniPath, "[INPUT]\r\nKeyOverlay=122,0,0,0\r\nKeyEffects=123,1,0,0\r\n"); // F11, Ctrl+F12

        BlimpShade.Configure(settings);

        var after = File.ReadAllText(iniPath);
        Assert.Contains("KeyOverlay=122,0,0,0", after);
        Assert.Contains("KeyEffects=123,1,0,0", after);
        Assert.Equal("F11", BlimpShade.KeyNameFromData(BlimpShade.ReadKeyData("KeyOverlay", settings.BlimpShadeMenuKey)));
        Assert.Equal("Ctrl+F12", BlimpShade.KeyNameFromData(BlimpShade.ReadKeyData("KeyEffects", settings.BlimpShadeSwitchKey)));

        // Missing keys are filled from Blimpstrap's defaults without disturbing the one that exists.
        File.WriteAllText(iniPath, "[INPUT]\r\nKeyOverlay=122,0,0,0\r\n");
        BlimpShade.Configure(settings);
        var filled = File.ReadAllText(iniPath);
        Assert.Contains("KeyOverlay=122,0,0,0", filled);
        Assert.Contains("KeyEffects=119,1,0,0", filled);
    }
}
