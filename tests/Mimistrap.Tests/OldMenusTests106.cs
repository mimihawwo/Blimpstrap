using System.Runtime.ExceptionServices;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Mimistrap.Core;
using Mimistrap.Views;
using Mimistrap.Views.Pages;

namespace Mimistrap.Tests;

public class OldMenusTests106
{
    private static Era Get(string id) => OldMenus.Eras.Single(e => e.Id == id);

    private static void OnUiThread(Action test)
    {
        ExceptionDispatchInfo? failed = null;
        var thread = new Thread(() => { try { test(); } catch (Exception ex) { failed = ExceptionDispatchInfo.Capture(ex); } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failed?.Throw();
    }

    /// <summary>Settings with things that no era may touch, in the same places the eras write to.</summary>
    private static Settings Used()
    {
        var s = new Settings();
        EnginePresets.All.First(p => p.Id == "quality").Set(s.FastFlags, 21);
        EnginePresets.All.First(p => p.Id == "title-bar").Set(s.FastFlags, 1);
        s.FastFlags["FFlagAddedByHand"] = "True";
        ModPresets.Set(s.Mods, ModPresets.Cursor, "2006");
        ModPresets.Set(s.Mods, ModPresets.DeathSound, "ouch");
        ModPresets.Set(s.Mods, ModPresets.AvatarBackground, "old");
        return s;
    }

    [Theory]
    [InlineData("today", null, null, null, "0", 0)]
    [InlineData("2024", "2022", null, null, "2", 1)]
    [InlineData("2021", "2022", "2020", "2020", "1", 1)]
    [InlineData("2018", "2018", "2015", "2014", "2015", 1)]
    [InlineData("2015", "2017", "2015", "2014", "2015", 1)]
    public void An_era_sets_every_row_and_nothing_else(string id, string? joining, string? bar, string? font, string menu, int others)
    {
        var s = Used();
        OldMenus.Apply(s, Get(id));
        Assert.Equal(id, OldMenus.Active(s)!.Id);
        Assert.Equal((joining, bar, font), (ModPresets.JoiningStyle(s), OldMenus.TopBar(s), s.Mods.Presets.GetValueOrDefault(ModPresets.MenuFont)));
        foreach (var p in OldMenus.Presets) Assert.Equal(p.Id != "old-menu" ? others : menu == "2015" ? 2 : int.Parse(menu), p.Current(s.FastFlags));
        Assert.Equal(menu, OldMenus.EscapeMenu(s));
        Assert.Equal(menu == "2015", ModPresets.HasOldEscapeMenu(s));

        // what was there before is still there, and the only new things belong to the rows
        var (before, menus) = (Used(), EnginePresets.All.Where(p => p.Section == "Classic menus").ToList());
        foreach (var (k, v) in before.FastFlags) Assert.True(JsonNode.DeepEquals(v, s.FastFlags[k]), k);
        foreach (var (k, v) in before.Mods.Presets) Assert.Equal(v, s.Mods.Presets[k]);
        var known = menus.SelectMany(p => p.Options).SelectMany(o => o.Flags.Keys.Concat(o.With.Keys)).ToHashSet();
        Assert.All(s.FastFlags.Select(f => f.Key).Except(before.FastFlags.Select(f => f.Key)), k => Assert.Contains(k, known));
        Assert.All(s.Mods.Presets.Keys.Except(before.Mods.Presets.Keys), k => Assert.Contains(k, new[] { ModPresets.Joining, ModPresets.TopBar, ModPresets.MenuFont, ModPresets.EscapeMenu }));
        Assert.Empty(s.Mods.Removed);
    }

    [Fact]
    public void Any_era_can_follow_any_other_and_Today_clears_everything()
    {
        foreach (var first in OldMenus.Eras)
            foreach (var second in OldMenus.Eras)
            {
                var (direct, after) = (Used(), Used());
                OldMenus.Apply(direct, second);
                OldMenus.Apply(after, first);
                OldMenus.Apply(after, second);
                Assert.Equal(direct.FastFlags.Select(f => $"{f.Key}={f.Value}").Order(), after.FastFlags.Select(f => $"{f.Key}={f.Value}").Order());
                Assert.Equal(direct.Mods.Presets.OrderBy(p => p.Key), after.Mods.Presets.OrderBy(p => p.Key));
            }
        var s = Used();
        s.FastFlags[ModPresets.TiltFlag] = "False"; // the 2022 screen of 0.10.4 and before
        s.FastFlags["FFlagPlayerListReskin4"] = "maybe";
        OldMenus.Apply(s, Get("2018"));
        OldMenus.Apply(s, Get("today"));
        Assert.Equal(Used().FastFlags.Select(f => f.Key).Order(), s.FastFlags.Select(f => f.Key).Order());
        Assert.Equal(Used().Mods.Presets.Keys.Order(), s.Mods.Presets.Keys.Order());
    }

    [Fact]
    public void One_changed_row_makes_it_your_own_mix()
    {
        Assert.Equal("today", OldMenus.Active(new Settings())!.Id);
        Action<Settings>[] changes =
        [
            s => OldMenus.SetJoining(s, "2018"), s => OldMenus.SetTopBar(s, "2015"), s => OldMenus.SetTopBar(s, null), s => ModPresets.Set(s.Mods, ModPresets.MenuFont, null),
            s => s.FastFlags["FFlagPlayerListReskin4"] = "maybe", .. OldMenus.Presets.Select(p => (Action<Settings>)(s => p.Set(s.FastFlags, 0))),
        ];
        foreach (var change in changes)
        {
            var s = new Settings();
            OldMenus.Apply(s, Get("2021"));
            change(s);
            Assert.Null(OldMenus.Active(s));
        }
    }

    [Theory]
    [InlineData("2018")]
    [InlineData("2015")]
    public void A_year_saved_before_the_drawn_menu_gets_it(string id)
    {
        var s = Used();
        OldMenus.Apply(s, Get(id));
        string Before(Settings of)
        {
            ModPresets.Set(of.Mods, ModPresets.EscapeMenu, null);
            EnginePresets.All.Single(p => p.Id == "old-topbar").Set(of.FastFlags, 0);
            of.MenuFlags = 5;
            return of.ToJson();
        }
        Assert.Equal(id, OldMenus.Active(Settings.Parse(Before(s)))!.Id);
        EnginePresets.All.Single(p => p.Id == "old-leaderboard").Set(s.FastFlags, 0); // a mix keeps the menu that was chosen
        var mix = Settings.Parse(Before(s));
        Assert.Equal(("2015", "2"), (OldMenus.TopBar(mix), OldMenus.EscapeMenu(mix)));
    }

    [Fact]
    public void Every_era_is_different_and_has_a_picture()
    {
        foreach (var e in OldMenus.Eras)
        {
            Assert.NotNull(Pictures.Embedded("era-" + e.Id));
            Assert.Contains(e.EscapeMenu, new[] { "0", "1", "2", "2015" });
        }
        Assert.Equal(OldMenus.Eras.Length, OldMenus.Eras.Select(e => (e.Joining, e.TopBar, e.Font, e.EscapeMenu, e.Others)).Distinct().Count());
    }

    [Fact]
    public void Tiles_mark_the_current_one_and_report_only_changes() => OnUiThread(() =>
    {
        var tiles = new PreviewTiles("Era", [new("a", "A"), new("b", "B")]);
        var picked = new List<string?>();
        tiles.Chosen += picked.Add;
        tiles.Show("a");
        var buttons = tiles.Children.Cast<RadioButton>().ToList();
        Assert.Equal([true, false], buttons.Select(b => b.IsChecked == true));
        foreach (var b in new[] { buttons[0], buttons[1], buttons[1] }) b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Equal(["b"], picked);
        tiles.Show("");
        Assert.All(buttons, b => Assert.False(b.IsChecked));
    });

    private class FoldedPage : SettingsPage
    {
        public override string Title => "Test";
        public override string Group => "Main";
        public override string Glyph => "";
        public Expander Folded { get; }
        public ScrollViewer Scroll => (ScrollViewer)Content;
        public FoldedPage() : base(new Settings(), "")
        {
            Add(new Border { Height = 900 });
            Folded = Fold("Change single things", "", () => Row("Leaderboard", "Players."), "Old menus");
            Add(new Border { Height = 900 });
        }
    }

    [Fact]
    public void The_search_finds_folded_rows_and_opens_the_fold() => OnUiThread(() =>
    {
        var page = new FoldedPage();
        var row = Assert.Single(page.Rows);
        Assert.False(page.Folded.IsExpanded);
        Assert.True(row.Matches(["old", "menus", "leaderboard"]));
        Assert.Equal("Old menus", row.Section);
        SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext()); // the outline of the row ends later, on this thread
        page.Measure(new Size(800, 600));
        page.Arrange(new Rect(0, 0, 800, 600));
        page.ScrollTo(row);
        page.UpdateLayout();
        Assert.True(page.Folded.IsExpanded);
        Assert.InRange(row.TranslatePoint(default, page.Scroll).Y, 0, 600 - row.ActualHeight);
    });

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void Slider_parts_share_one_middle_and_the_rail_goes_on_after_the_thumb(double scale) => OnUiThread(() =>
    {
        var styles = (ResourceDictionary)Application.LoadComponent(new Uri("/Blimpstrap;component/Views/SliderStyle.xaml", UriKind.Relative));
        for (int value = 0; value <= 21; value++)
        {
            var slider = new Slider { Style = (Style)styles["BlimpSlider"], Width = 200, Maximum = 21, Value = value };
            var host = new Grid { Width = 240, Height = 60, UseLayoutRounding = true, Children = { slider } };
            VisualTreeHelper.SetRootDpi(host, new DpiScale(scale, scale));
            host.Measure(new Size(240, 60));
            host.Arrange(new Rect(0, 0, 240, 60));
            host.UpdateLayout();
            Rect At(FrameworkElement e) => e.TransformToAncestor(slider).TransformBounds(new Rect(e.RenderSize));
            var rail = At((FrameworkElement)slider.Template.FindName("Rail", slider));
            var track = (Track)slider.Template.FindName("PART_Track", slider);
            var (thumb, fill) = (At(track.Thumb), At((FrameworkElement)track.DecreaseRepeatButton.Template.FindName("Fill", track.DecreaseRepeatButton)));
            double Middle(Rect r) => r.Top + r.Height / 2;
            Assert.Equal(Middle(rail), Middle(thumb), 3);
            Assert.Equal(Middle(rail), Middle(fill), 3);
            Assert.Equal((2, 198), (Math.Round(rail.Left, 3), Math.Round(rail.Right, 3)));
            Assert.Equal(value / 21.0 * 180 + 10, thumb.Left + thumb.Width / 2, 0.81); // at most half a pixel of rounding, twice
            Assert.InRange(fill.Right, thumb.Left + 1, thumb.Right - 1); // ends under the thumb
        }
    });
}
