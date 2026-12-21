using System.Windows.Media;
using Mimistrap.Core;
using Mimistrap.Loaders;
using Mimistrap.Views;

namespace Mimistrap.Tests;

/// <summary>Where the blimp and its bar are, the colours by the hour, and what each launch window shows.</summary>
public class SkyTests060
{
    private const double Frame = 1 / 60.0;

    [Theory]
    [InlineData(1 / 30.0)]
    [InlineData(1 / 60.0)]
    [InlineData(1 / 240.0)]
    public void Without_progress_the_blimp_circles_and_the_bar_only_goes_right(double frame)
    {
        var f = new SkyFlight();
        double low = 1, high = 0, far = 0;
        for (double t = 0; t < 20; t += frame)
        {
            double left = f.Left;
            f.Step(frame);
            Assert.True(f.Left > left || f.Left < 0, "the bar went back"); // it starts again where nobody sees it
            Assert.Equal(SkyFlight.Segment, f.Right - f.Left, 9);
            (low, high, far) = (Math.Min(low, f.Place), Math.Max(high, f.Place), Math.Max(far, f.Far));
        }
        Assert.Equal(SkyFlight.Segment / 2, low, 2);
        Assert.Equal(1 - SkyFlight.Segment / 2, high, 2);
        Assert.Equal(1, far, 2);
    }

    /// <summary>A launch with everything in it: checking, installing in jumps, a second download, a short gap, and waiting for Roblox.</summary>
    private static double? Launch(double t) => t switch { < 4.3 => null, < 9 => (t - 4.3) / 10, < 9.2 => null, < 11 => 0.47, < 12 => 0.44, < 15 => 0.9, < 19 => 0.05, < 23 => null, < 26 => 0.3, < 31 => 1, _ => null };

    [Theory]
    [InlineData(1 / 30.0)]
    [InlineData(1 / 60.0)]
    [InlineData(1 / 240.0)]
    public void Blimp_never_jumps_and_never_flies_backwards(double frame)
    {
        var f = new SkyFlight();
        for (double t = 0; t < 45; t += frame)
        {
            f.Progress = Launch(t);
            var (place, far, heading, right) = (f.Place, f.Far, f.Heading, f.Right);
            f.Step(frame);
            double speed = (f.Place - place) / frame;
            Assert.InRange(Math.Abs(speed), 0, 2.2);
            Assert.InRange(Math.Abs(f.Far - far) / frame, 0, 3);
            double turned = Math.Abs(Math.IEEERemainder(f.Heading - heading, 2 * Math.PI)) / frame;
            Assert.True(turned < 6, $"turned {turned} at {t}");
            if (Math.Abs(speed) > 0.12) Assert.True(Math.Sign(speed) == Math.Sign(Math.Cos(f.Heading)), $"backwards at {t}: {speed}, {f.Heading}");
            Assert.True(f.Right >= right - 1e-9 || f.Left <= 0, "the bar went back");
        }
    }

    [Fact]
    public void Blimp_turns_like_a_round_body()
    {
        Assert.Equal(82, Airship.HalfWidth(Math.PI / 2), 6); // its round front, not a thin line
        for (double a = -Math.PI; a <= Math.PI; a += 0.01) Assert.InRange(Airship.HalfWidth(a), 82 - 1e-9, 172 + 1e-9);
    }

    [Fact]
    public void Blimp_follows_progress_works_harder_when_it_is_fast_and_rests_when_it_stalls()
    {
        SkyFlight Run(double perSecond, double pause)
        {
            var f = new SkyFlight { Progress = 0 };
            f.Settle();
            for (double t = 0; t < 4; t += Frame) { f.Progress = t * perSecond; f.Step(Frame); }
            for (double t = 0; t < pause; t += Frame) f.Step(Frame);
            return f;
        }
        var (slow, fast, stalled) = (Run(0.03, 0), Run(0.2, 0), Run(0.2, 5));
        Assert.True(fast.Power > slow.Power * 1.5 && fast.Wind > slow.Wind);
        Assert.InRange(stalled.Power, 0, 0.01);
        Assert.Equal(0.8, stalled.Right, 2);
        Assert.Equal((0, 0), (stalled.Left, stalled.Heading));
        Assert.Equal(SkyFlight.Segment / 2 + 0.8 * (1 - SkyFlight.Segment), stalled.Place, 2);
    }

    [Fact]
    public void A_full_bar_stays_full_while_the_blimp_circles()
    {
        var f = new SkyFlight { Progress = 0.9 };
        f.Settle();
        f.Progress = 1;
        for (int i = 0; i < 180; i++) f.Step(Frame);
        f.Progress = null;
        double low = 1, high = 0;
        for (int i = 0; i < 600; i++)
        {
            f.Step(Frame);
            Assert.Equal((0, 1), (f.Left, Math.Round(f.Right, 2)));
            (low, high) = (Math.Min(low, f.Place), Math.Max(high, f.Place));
        }
        Assert.True(low < 0.16 && high > 0.84);
    }

    [Fact]
    public void Night_has_stars_and_a_moon_and_day_has_a_sun()
    {
        var (night, noon) = (SkyLook.Of(SkyLook.Time, 1), SkyLook.Of(SkyLook.Time, 12.5));
        Assert.Equal((1, 0, 1), (night.Stars, night.Sun, night.Moon));
        Assert.Equal((0, 1, 0), (noon.Stars, noon.Sun, noon.Moon));
        Assert.True(Light(noon.Colors[2]) > Light(night.Colors[2]) * 2);
        Assert.Equal(SkyLook.Of("dusk", 3).Colors, SkyLook.Of("dusk", 15).Colors);
    }

    [Fact]
    public void Colours_blend_without_steps_also_over_midnight()
    {
        for (int m = 0; m < 24 * 60; m++)
        {
            var (a, b) = (SkyLook.Of(SkyLook.Time, m / 60.0), SkyLook.Of(SkyLook.Time, (m + 1) / 60.0));
            foreach (var (x, y) in a.Colors.Zip(b.Colors)) Assert.True(Math.Abs(x.R - y.R) + Math.Abs(x.G - y.G) + Math.Abs(x.B - y.B) < 12, $"minute {m}");
            Assert.InRange(Math.Abs(a.Stars - b.Stars) + Math.Abs(a.Sun - b.Sun) + Math.Abs(a.Moon - b.Moon), 0, 0.04);
        }
    }

    public static TheoryData<string, double> EverySky()
    {
        var all = new TheoryData<string, double>();
        foreach (var p in Sky.Palettes) all.Add(p.Id, 0);
        for (double h = 0; h < 24; h += 0.5) all.Add(SkyLook.Time, h);
        return all;
    }

    /// <summary>Contrast as in WCAG: 4.5 for text, 3 for large text. With a cloud right behind the text.</summary>
    [Theory]
    [MemberData(nameof(EverySky))]
    public void White_text_stays_readable(string palette, double hour)
    {
        var look = SkyLook.Of(palette, hour);
        double Contrast(double x, double y, double shade, double strength = 1)
        {
            var back = look.Behind(x, y, shade);
            byte Part(byte b) => (byte)(255 * strength + b * (1 - strength));
            return (Light(Color.FromRgb(Part(back.R), Part(back.G), Part(back.B))) + 0.05) / (Light(back) + 0.05);
        }
        Assert.True(Contrast(0.75, 0.77, Sky.TextShade) >= 4.5, "status of the launch window");
        Assert.True(Contrast(0.30, 0.62, Sky.TextShade) >= 4.5, "line in the About banner");
        Assert.True(Contrast(0.65, 0.66, Sky.TextShade) >= 3, "name in the opening scene");
        Assert.True(Contrast(0.62, 0.60, Sky.TextShade * SetupWindow.SceneShade) >= 3, "name in the first scene of the setup");
        Assert.True(Contrast(0.70, 0.63, Sky.TextShade, 0.9) >= 4.5, "text on the first and last page of the setup");
        Assert.True(Contrast(0.70, 0.20, Sky.TextShade, 0.85) >= 4.5, "text at the top of a setup page");
    }

    private static double Light(Color c)
    {
        static double Line(byte b) { double v = b / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        return 0.2126 * Line(c.R) + 0.7152 * Line(c.G) + 0.0722 * Line(c.B);
    }

    [Theory]
    [InlineData("sky", LoaderParts.Sky)]
    [InlineData("classic-light", LoaderParts.Title | LoaderParts.BigLogo)]
    [InlineData("classic-dark", LoaderParts.Title | LoaderParts.BigLogo)]
    [InlineData("black", LoaderParts.Title | LoaderParts.BigLogo)]
    [InlineData("legacy-2011", LoaderParts.Title)]
    [InlineData("legacy-2008", LoaderParts.Title)]
    [InlineData("vista", LoaderParts.Title)]
    [InlineData("joining-2017", LoaderParts.Title)]
    [InlineData("joining-2018", LoaderParts.Title)]
    [InlineData("joining-2022", LoaderParts.Title)]
    [InlineData("glass", LoaderParts.BigLogo)]
    [InlineData("terminal", LoaderParts.Title)]
    public void Styles_know_what_they_show(string id, LoaderParts parts) => Assert.Equal(parts, LoaderCatalog.All.Single(s => s.Id == id).Parts);

    [Fact]
    public void Time_of_day_is_off_by_default_and_keeps_the_chosen_colours()
    {
        var s = Settings.Parse("""{"LoaderStyle":"sky","SkyColors":"aurora","DiscordMode":"Off"}""");
        Assert.Equal("aurora", s.SkyPalette);
        s.SkyFollowsTime = true;
        s = s.Clone();
        Assert.Equal(SkyLook.Time, s.SkyPalette);
        Assert.Equal("aurora", s.SkyColors);
    }
}
