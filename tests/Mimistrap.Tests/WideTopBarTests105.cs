using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mimistrap.Core;
using Mimistrap.Views;

namespace Mimistrap.Tests;

public class WideTopBarTests105
{
    /// <summary>Like Menu/Hamburger@2x.png of client 0.751: three white lines, 6 of 50 high, each with a soft shadow below.</summary>
    internal static byte[] Hamburger() => Png(64, 50, dc =>
    {
        int[] shadow = [99, 76, 50, 27, 12, 3];
        for (int i = 0; i < 3; i++)
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(4, 2 + i * 18, 56, 6));
            for (int y = 0; y < shadow.Length; y++) dc.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)shadow[y], 0, 0, 0)), null, new Rect(4, 8 + i * 18 + y, 56, 1));
        }
    });

    private static byte[] Png(int w, int h, Action<DrawingContext> draw)
    {
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(Render(w, h, draw)));
        var stream = new MemoryStream();
        png.Save(stream);
        return stream.ToArray();
    }

    private static RenderTargetBitmap Render(int w, int h, Action<DrawingContext> draw)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) draw(dc);
        var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return bitmap;
    }

    private static BitmapSource Read(byte[] png) => BitmapFrame.Create(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

    /// <summary>What the overlay gets to see: the corner of the game with Roblox's bar of 2020 in it.</summary>
    private static ScreenPicture Corner(double scale, uint behind, double lines = 1, bool chat = false, Action<DrawingContext>? more = null)
    {
        int w = (int)Math.Round(WideTopBar.LookWidth * scale), h = (int)Math.Round(WideTopBar.LookHeight * scale);
        var picture = Render(w, h, dc =>
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb((byte)(behind >> 16), (byte)(behind >> 8), (byte)behind)), null, new Rect(0, 0, w, h));
            dc.PushTransform(new ScaleTransform(scale, scale));
            if (lines > 0) dc.DrawImage(Read(WideTopBar.LinesInsteadOfLogo(Hamburger(), scale > 1 ? 2 : 1)), new Rect(16 - 12 * lines, 16 - 12 * lines, 24 * lines, 24 * lines));
            if (chat) dc.DrawRectangle(Brushes.White, null, new Rect(49, 6, 23, 16));
            more?.Invoke(dc);
        });
        var pixels = new int[w * h];
        new FormatConvertedBitmap(picture, PixelFormats.Bgr32, null, 0).CopyPixels(pixels, w * 4, 0);
        return new(w, h, pixels.Select(p => p & 0xFFFFFF).ToArray());
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(1.75)]
    [InlineData(2.0)]
    public void The_strip_shows_only_behind_robloxs_own_bar(double scale)
    {
        foreach (uint behind in new uint[] { 0x000000, 0x402010, 0x80A0C0, 0xFFFFFF }) // also in front of a white sky
        {
            Assert.True(WideTopBar.IsThere(Corner(scale, behind), scale), $"{behind:X6}");
            Assert.False(WideTopBar.IsThere(Corner(scale, behind, lines: 0), scale), $"{behind:X6}"); // a game that hides it, a loading screen, a menu of Roblox
            Assert.False(WideTopBar.IsThere(Corner(scale, behind, lines: 1.25), scale), $"{behind:X6}"); // Roblox makes the button larger while its menu is open
        }
        Assert.False(WideTopBar.IsThere(Corner(scale, 0x202020, lines: 0, more: dc => dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, 80, 14))), scale)); // something white over it
        Assert.True(WideTopBar.IsThere(Corner(scale, 0x202020, more: dc => dc.DrawRectangle(Brushes.Black, null, new Rect(22, 8, 3, 16))), scale)); // the mouse pointer
    }

    [Fact]
    public void The_chat_button_is_left_out_of_the_strip_when_there_is_one()
    {
        Assert.True(WideTopBar.HasChat(Corner(1, 0x402010, chat: true), 1));
        Assert.False(WideTopBar.HasChat(Corner(1, 0x402010), 1));
        Assert.True(WideTopBar.HasChat(Corner(1.5, 0x402010, chat: true), 1.5));
    }

    /// <summary>The screen is read with the strip on it, so it must not hide what it looks for.</summary>
    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(1.75)]
    [InlineData(2.0)]
    public void The_strip_leaves_free_what_it_looks_for(double scale)
    {
        ExceptionDispatchInfo? failed = null;
        var thread = new Thread(() => { try { Check(); } catch (Exception ex) { failed = ExceptionDispatchInfo.Capture(ex); } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failed?.Throw();

        void Check()
        {
            Action<DrawingContext> Strip(bool cut) => dc =>
            {
                var strip = WideTopBar.Strip(400, cut);
                (strip.Width, strip.Height) = (400 * scale, WideTopBar.Height * scale);
                strip.Measure(new Size(400 * scale, 100));
                strip.Arrange(new Rect(0, 0, 400 * scale, WideTopBar.Height * scale));
                strip.UpdateLayout();
                var picture = new RenderTargetBitmap((int)(400 * scale), (int)(WideTopBar.Height * scale), 96, 96, PixelFormats.Pbgra32);
                picture.Render(strip);
                dc.DrawImage(picture, new Rect(-WideTopBar.LookX, -WideTopBar.LookY, picture.PixelWidth / scale, picture.PixelHeight / scale));
            };
            foreach (uint behind in new uint[] { 0x000000, 0x402010, 0x80A0C0, 0xFFFFFF })
            {
                foreach (var chat in new[] { false, true })
                    Assert.True(WideTopBar.IsThere(Corner(scale, behind, chat: chat, more: Strip(chat)), scale, strip: true), $"{behind:X6}");
                Assert.False(WideTopBar.IsThere(Corner(scale, behind, lines: 0, more: Strip(false)), scale, strip: true), $"{behind:X6}"); // the bar goes away under it
            }
            Assert.True(WideTopBar.HasChat(Corner(scale, 0x402010, chat: true, more: Strip(true)), scale));
            Assert.True(WideTopBar.HasChat(Corner(scale, 0x402010, chat: true, more: Strip(false)), scale, covered: true)); // the chat is turned on later
            Assert.False(WideTopBar.HasChat(Corner(scale, 0x402010, more: Strip(true)), scale)); // and off again
            Assert.False(WideTopBar.HasChat(Corner(scale, 0x402010, more: Strip(false)), scale, covered: true));
        }
    }

    [Fact]
    public void Robloxs_own_pictures_are_used_in_the_right_sizes()
    {
        var mods = new ModSettings();
        ModPresets.Set(mods, ModPresets.TopBar, "2015");
        string? asked = null;
        var files = ModPresets.Files(mods, [], f => { asked = f; return Hamburger(); });
        Assert.Equal(6, files.Count);
        foreach (var (size, times) in new[] { ("", 1), ("@2x", 2), ("@3x", 3) })
        {
            var logo = Read(files[$@"content\textures\ui\TopBar\coloredlogo{size}.png"]());
            Assert.Equal((24 * times, 24 * times), (logo.PixelWidth, logo.PixelHeight));
            var empty = Read(files[$@"content\textures\ui\TopBar\iconBase{size}.png"]());
            Assert.Equal((32 * times, 32 * times), (empty.PixelWidth, empty.PixelHeight));
            var pixels = new byte[empty.PixelWidth * empty.PixelHeight * 4];
            new FormatConvertedBitmap(empty, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, empty.PixelWidth * 4, 0);
            Assert.All(pixels, p => Assert.Equal(0, p));
        }
        Assert.Equal(@"content\textures\ui\Menu\Hamburger@2x.png", asked);
    }

    [Fact]
    public void A_bar_chosen_in_the_first_builds_gets_the_flags_of_the_2020_one()
    {
        var bar = EnginePresets.All.Single(p => p.Id == "old-topbar");
        foreach (var version in new[] { "", "\"MenuFlags\":3," })
        {
            var s = Settings.Parse("{" + version + """ "Mods":{"Presets":{"top-bar":"2015"}},"FastFlags":{"Mine":"1"}}""");
            Assert.Equal(1, bar.Current(s.FastFlags));
            Assert.Equal("1", (string?)s.FastFlags["Mine"]);
            bar.Set(s.FastFlags, 0); // taken out by hand later
            Assert.Equal(0, bar.Current(Settings.Parse(s.ToJson()).FastFlags));
        }
        Assert.Equal(0, bar.Current(Settings.Parse("""{"MenuFlags":3,"FastFlags":{}}""").FastFlags));
        Assert.Equal(0, bar.Current(Settings.Parse("""{"Mods":null}""").FastFlags));
    }
}
