using System.Buffers.Binary;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mimistrap.Core;

/// <summary>Turns a picture into the format of Roblox's own sky files: DDS, DXT1, 1024x1024, 11 mip levels.</summary>
public static class SkyTexture
{
    public const int Size = 1024;

    public static byte[] FromImage(string file)
    {
        var image = new BitmapImage();
        try
        {
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            image.DecodePixelWidth = image.DecodePixelHeight = Size;
            image.UriSource = new Uri(Path.GetFullPath(file));
            image.EndInit();
        }
        catch (Exception ex) { throw new InvalidDataException("This picture could not be read.", ex); }
        var pixels = new byte[Size * Size * 4];
        new FormatConvertedBitmap(image, PixelFormats.Bgr32, null, 0).CopyPixels(pixels, Size * 4, 0);
        return Encode(pixels, Size);
    }

    /// <param name="bgra">Square picture, 4 bytes per pixel. Alpha is ignored.</param>
    /// <param name="size">A power of two.</param>
    public static byte[] Encode(byte[] bgra, int size)
    {
        int mips = System.Numerics.BitOperations.Log2((uint)size) + 1;
        var output = new MemoryStream();
        output.Write(Header(size, mips));
        while (true)
        {
            for (int y = 0; y < size; y += 4)
                for (int x = 0; x < size; x += 4)
                    WriteBlock(output, bgra, size, x, y);
            if (size == 1) return output.ToArray();
            bgra = Halve(bgra, size);
            size /= 2;
        }
    }

    private static byte[] Header(int size, int mips)
    {
        var h = new byte[128];
        void Put(int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(h.AsSpan(offset), value);
        "DDS "u8.CopyTo(h);
        Put(4, 124);
        Put(8, 0xA1007); // caps, height, width, pixel format, mip count, linear size
        Put(12, size);
        Put(16, size);
        Put(20, size * size / 2);
        Put(28, mips);
        Put(76, 32);
        Put(80, 4); // the format is a four character code
        "DXT1"u8.CopyTo(h.AsSpan(84));
        Put(108, 0x401008); // texture, complex, mipmap
        return h;
    }

    private static byte[] Halve(byte[] src, int size)
    {
        int half = size / 2;
        var dst = new byte[half * half * 4];
        for (int y = 0; y < half; y++)
            for (int x = 0; x < half; x++)
                for (int c = 0; c < 3; c++)
                {
                    int i = (y * 2 * size + x * 2) * 4 + c;
                    dst[(y * half + x) * 4 + c] = (byte)((src[i] + src[i + 4] + src[i + size * 4] + src[i + size * 4 + 4] + 2) / 4);
                }
        return dst;
    }

    /// <summary>One 4x4 block: two 565 end colours and a 2 bit choice per pixel.</summary>
    private static void WriteBlock(Stream output, byte[] src, int size, int left, int top)
    {
        Span<(int B, int G, int R)> px = stackalloc (int, int, int)[16];
        (int B, int G, int R) sum = default;
        for (int i = 0; i < 16; i++)
        {
            int at = (Math.Min(top + i / 4, size - 1) * size + Math.Min(left + i % 4, size - 1)) * 4;
            px[i] = (src[at], src[at + 1], src[at + 2]);
            sum = (sum.B + px[i].B, sum.G + px[i].G, sum.R + px[i].R);
        }
        // end colours: the pixel farthest from the average, and the one farthest from that
        var a = Farthest(px, (sum.B / 16, sum.G / 16, sum.R / 16));
        ushort c0 = To565(a), c1 = To565(Farthest(px, a));
        if (c0 < c1) (c0, c1) = (c1, c0); // c0 > c1 selects the mode with four colours

        uint bits = 0;
        if (c0 != c1)
        {
            var (p, q) = (From565(c0), From565(c1));
            Span<(int B, int G, int R)> palette = [p, q, Mix(p, q), Mix(q, p)];
            for (int i = 0; i < 16; i++)
            {
                int best = 0;
                for (int k = 1; k < 4; k++) if (Distance(px[i], palette[k]) < Distance(px[i], palette[best])) best = k;
                bits |= (uint)best << (i * 2);
            }
        }
        Span<byte> block = stackalloc byte[8];
        BinaryPrimitives.WriteUInt16LittleEndian(block, c0);
        BinaryPrimitives.WriteUInt16LittleEndian(block[2..], c1);
        BinaryPrimitives.WriteUInt32LittleEndian(block[4..], bits);
        output.Write(block);
    }

    private static (int B, int G, int R) Farthest(Span<(int B, int G, int R)> px, (int B, int G, int R) from)
    {
        var best = px[0];
        foreach (var p in px) if (Distance(p, from) > Distance(best, from)) best = p;
        return best;
    }

    private static int Distance((int B, int G, int R) a, (int B, int G, int R) b) =>
        (a.B - b.B) * (a.B - b.B) + (a.G - b.G) * (a.G - b.G) + (a.R - b.R) * (a.R - b.R);

    private static (int B, int G, int R) Mix((int B, int G, int R) a, (int B, int G, int R) b) =>
        ((2 * a.B + b.B) / 3, (2 * a.G + b.G) / 3, (2 * a.R + b.R) / 3);

    private static ushort To565((int B, int G, int R) c) =>
        (ushort)((c.R * 31 + 127) / 255 << 11 | (c.G * 63 + 127) / 255 << 5 | (c.B * 31 + 127) / 255);

    private static (int B, int G, int R) From565(ushort c) => ((c & 31) * 255 / 31, (c >> 5 & 63) * 255 / 63, (c >> 11) * 255 / 31);
}
