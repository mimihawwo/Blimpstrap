using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Mimistrap.Core;
using Mimistrap.Loaders;
using Mimistrap.Views;
using Mimistrap.Views.Pages;

namespace Mimistrap.Tests;

/// <summary>Themes, the window's place, the focus outline and the tool versions.</summary>
public class LookTests080
{
    private static double Light(int rgb)
    {
        static double Line(int b) { double v = b / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        return 0.2126 * Line(rgb >> 16) + 0.7152 * Line(rgb >> 8 & 255) + 0.0722 * Line(rgb & 255);
    }
    private static double Contrast(int a, int b) { var (x, y) = (Light(a), Light(b)); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }

    [Fact]
    public void Every_theme_is_readable()
    {
        Assert.Equal(AppColours.All.Length, AppColours.All.Select(c => c.Id).Distinct().Count());
        foreach (var c in AppColours.All)
        {
            foreach (var a in c.Accent) Assert.True(Contrast(0xFFFFFF, a) >= 4.3, $"{c.Name}: button {a:X}");
            foreach (var d in c.Dark.Concat(c.Chosen)) Assert.True(Contrast(0xFFFFFF, d) >= 7, $"{c.Name}: dark {d:X}");
            foreach (var l in c.Light) Assert.True(Contrast(0x1A1A1A, l) >= 12, $"{c.Name}: light {l:X}");
        }
        Assert.Equal("blimp", AppColours.Get("gone").Id);
    }

    [Fact]
    public void Window_only_returns_to_a_place_that_can_be_reached()
    {
        var screens = new Rect(-1920, 0, 4480, 1440);
        Assert.NotNull(MainWindow.Fits(new Rect(-1900, 30, 1080, 770), screens));
        Assert.Null(MainWindow.Fits(new Rect(5000, 30, 1080, 770), screens)); // that screen is gone
        Assert.Null(MainWindow.Fits(new Rect(100, -300, 1080, 770), screens)); // no title bar to hold it by
        Assert.Null(MainWindow.Fits(new Rect(2500, 100, 1080, 770), screens));
    }

    [Fact]
    public void Outline_shows_for_tab_and_not_for_alt()
    {
        var f = new FocusOutline();
        f.See(Key.Tab);
        Assert.True(f.Shown);
        f.See(Key.System); // that is what WPF calls Alt
        Assert.False(f.Shown);
        f.See(Key.A);
        Assert.False(f.Shown);
    }

    [Fact]
    public void Damaged_look_settings_are_repaired()
    {
        var s = Settings.Parse("""{"LoaderStyle":"sky","AppColours":null,"AppPicture":"..\\..\\secret.png","AppPictureStrength":7,"ShadersVersion":"x"}""");
        Assert.Equal(("blimp", null, 0.35, "Mimi"), (s.AppColours, s.AppPicture, s.AppPictureStrength, s.ShadersVersion));
    }

    [Fact]
    public void Title_bar_choice_is_one_flag_and_goes_away_again()
    {
        var p = EnginePresets.All.Single(p => p.Id == "title-bar");
        var s = new Settings();
        p.Set(s.FastFlags, 1);
        Assert.Equal("False", s.FastFlags["FFlagCustomTitleBarM1Enabled9"]!.ToString());
        p.Set(s.FastFlags, 0);
        Assert.Empty(s.FastFlags);
        Assert.False(p.Supported); // so the page has to ask for Fleasion
    }

    [Fact]
    public void Changelog_starts_with_this_version() =>
        Assert.Equal(typeof(App).Assembly.GetName().Version!.ToString(3), ChangelogPage.Versions[0].Version);
}
