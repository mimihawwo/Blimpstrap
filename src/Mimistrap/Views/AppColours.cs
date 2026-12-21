using System.Windows;
using System.Windows.Media;

namespace Mimistrap.Views;

/// <summary>A colour scheme for Blimpstrap's own windows. Each has a dark and a light side.</summary>
/// <param name="Dark">The background from top to bottom.</param>
/// <param name="Accent">Buttons and switches: normal, pointed at, pressed. White text has to be readable on it.</param>
/// <param name="Chosen">The selected page in the sidebar when it is dark, from left to right.</param>
public record AppColours(string Id, string Name, int[] Dark, int[] Light, int[] Accent, int[] Chosen)
{
    public static readonly AppColours[] All =
    [
        new("blimp", "Blimp", [0x120D22, 0x1C1233, 0x2A1538], [0xFFF8FC, 0xF8F0FB, 0xF1E6F8], [0xD63A86, 0xC43179, 0xAE2A6B], [0x7A2A5E, 0x46234F]),
        new("black", "Black", [0x08080A, 0x0C0C0F, 0x111115], [0xFFFFFF, 0xFAFAFB, 0xF3F3F5], [0x6B6F7B, 0x5E626D, 0x50545E], [0x33353D, 0x212329]),
        new("ocean", "Ocean", [0x07141F, 0x0A2031, 0x0C2E45], [0xF6FBFE, 0xEBF5FB, 0xDCEDF8], [0x0B78B8, 0x096AA3, 0x085C8D], [0x0F5A87, 0x113C58]),
        new("forest", "Forest", [0x0A1610, 0x0F2219, 0x153124], [0xF8FCF9, 0xEEF8F1, 0xE1F1E6], [0x23824F, 0x1E7346, 0x19633C], [0x20633F, 0x1C4430]),
        new("sunset", "Sunset", [0x1A0D18, 0x2D1420, 0x451D22], [0xFFFAF6, 0xFEF2EA, 0xFBE5DA], [0xC74B28, 0xB54323, 0x9E3A1E], [0x8A3A2C, 0x55272A]),
        new("cherry", "Cherry", [0x16070B, 0x280C13, 0x3C111C], [0xFFF9FA, 0xFDEFF1, 0xF9E1E5], [0xCB2E4A, 0xB82741, 0xA12138], [0x86253A, 0x521B28]),
        new("grape", "Grape", [0x0F0B24, 0x191238, 0x261A52], [0xFBF9FF, 0xF3EFFE, 0xE8E1FC], [0x7552E0, 0x6844D0, 0x5B39BB], [0x4E3AA0, 0x33276A]),
        new("mint", "Mint", [0x071716, 0x0A2423, 0x0D3432], [0xF6FDFC, 0xE9F8F6, 0xDAF2EF], [0x0E8078, 0x0C716A, 0x0A625C], [0x0F544F, 0x103B38]),
        new("coffee", "Coffee", [0x15100C, 0x211914, 0x30241B], [0xFDFAF6, 0xF7F0E8, 0xEFE4D7], [0x9A6233, 0x88562C, 0x764A25], [0x694527, 0x453020]),
    ];

    public static AppColours Get(string? id) => All.FirstOrDefault(c => c.Id == id) ?? All[0];

    /// <summary>A small window in these colours, 16:9.</summary>
    public ImageSource Picture(bool dark)
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            var card = new SolidColorBrush(dark ? Color.FromArgb(22, 255, 255, 255) : Color.FromArgb(190, 255, 255, 255));
            var line = new SolidColorBrush(dark ? Color.FromArgb(120, 255, 255, 255) : Color.FromArgb(110, 0, 0, 0));
            var accent = Look.Solid(Accent[0]);
            dc.DrawRectangle(Look.Fade(90, dark ? Dark : Light), null, new Rect(0, 0, 320, 180));
            dc.DrawEllipse(accent, null, new Point(26, 24), 8, 8);
            for (int i = 0; i < 5; i++)
            {
                if (i == 1) dc.DrawRoundedRectangle(dark ? Look.Fade(0, Chosen) : new SolidColorBrush(Color.FromArgb(70, accent.Color.R, accent.Color.G, accent.Color.B)), null, new Rect(12, 46 + i * 24, 76, 19), 6, 6);
                dc.DrawRoundedRectangle(line, null, new Rect(22, 53 + i * 24, 44 + i % 2 * 10, 5), 2.5, 2.5);
            }
            dc.DrawRoundedRectangle(line, null, new Rect(104, 20, 92, 9), 4, 4);
            for (int i = 0; i < 3; i++)
            {
                dc.DrawRoundedRectangle(card, null, new Rect(104, 46 + i * 38, 200, 31), 7, 7);
                dc.DrawRoundedRectangle(line, null, new Rect(116, 59 + i * 38, 80 - i * 14, 5), 2.5, 2.5);
                dc.DrawRoundedRectangle(accent, null, new Rect(268, 54 + i * 38, 26, 14), 7, 7);
                dc.DrawEllipse(Brushes.White, null, new Point(287, 61 + i * 38), 4, 4);
            }
            dc.DrawRoundedRectangle(accent, null, new Rect(246, 160, 58, 14), 5, 5);
        }
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }
}
