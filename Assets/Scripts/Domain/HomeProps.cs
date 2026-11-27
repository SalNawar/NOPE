using System;
using System.Collections.Generic;

/// <summary>One flat rectangle of a Home prop, in the pixels of the 2560 x 1440 evening plate (origin top left), as an RGB colour.</summary>
public readonly struct PropRect
{
    /// <summary>Left edge (plate px).</summary>
    public readonly int X;
    /// <summary>Top edge (plate px).</summary>
    public readonly int Y;
    /// <summary>Width (plate px).</summary>
    public readonly int W;
    /// <summary>Height (plate px).</summary>
    public readonly int H;
    /// <summary>Colour as 0xRRGGBB.</summary>
    public readonly int Rgb;

    /// <summary>A rectangle.</summary>
    public PropRect(int x, int y, int w, int h, int rgb)
    {
        X = x;
        Y = y;
        W = w;
        H = h;
        Rgb = rgb;
    }
}

/// <summary>
/// The objects an owned house upgrade puts in the Home room (Saleh 2026-11-13,
/// "close all feedback"; final_1111 E2E_VERDICT: a bought upgrade left the room
/// bare). No upgrade has real art, so each is a small object of flat
/// rectangles in the plate's muted palette, registered to the evening plate
/// (D62) so it stays on its spot at any aspect. Every object has a fixed place
/// that clears the bed, the sleep panel, the HUD and the TV. Pure data: the UI
/// draws it (HomeUIController.ShowProps).
/// </summary>
public static class HomeProps
{
    /// <summary>The evening plate's width in px.</summary>
    public const int PlateW = 2560;

    /// <summary>The evening plate's height in px.</summary>
    public const int PlateH = 1440;

    /// <summary>Boxes (x, y, w, h in plate px) no prop may touch: the sleep panel, the bed, the chair, the TV and crate, the HUD bar, the cheats line.</summary>
    public static readonly int[][] KeepOut =
    {
        new[] { 740, 440, 1130, 600 },
        new[] { 1330, 730, 1060, 330 },
        new[] { 1965, 1035, 440, 260 },
        new[] { 700, 750, 350, 480 },
        new[] { 0, 0, 2560, 100 },
        new[] { 0, 1370, 700, 70 },
    };

    /// <summary>The plate part a 5:4 frame still shows (plate px): x from 380 to 2180.</summary>
    public static readonly int[] SafeX = { 380, 2180 };

    private const int Shadow = 0x120E1A;
    private const int Brass = 0x8A6F3D;
    private const int Steel = 0x5E6770;
    private const int Dark = 0x2A2A24;
    private const int Brick = 0x8A3E3A;
    private const int Green = 0x4E7A52;
    private const int Wood = 0x7A5A3A;

    private static PropRect R(int x, int y, int w, int h, int rgb) => new PropRect(x, y, w, h, rgb);

    private static readonly Dictionary<string, PropRect[]> Table = new Dictionary<string, PropRect[]>(StringComparer.Ordinal)
    {
        // The window sill, left.
        { "house_draught_seals", new[] { R(392, 746, 308, 14, 0xC9C2A8), R(462, 746, 3, 14, 0xA39B82), R(532, 746, 3, 14, 0xA39B82), R(602, 746, 3, 14, 0xA39B82) } },
        { "house_corner_flat", new[] { R(412, 708, 160, 17, 0xB89F5A), R(410, 725, 165, 20, 0xA08560) } },
        { "house_plant", new[] { R(606, 640, 24, 70, Green), R(640, 626, 24, 84, Green), R(662, 654, 28, 56, Green), R(610, 640, 16, 10, 0x6B9A6E), R(644, 626, 16, 10, 0x6B9A6E), R(610, 705, 70, 40, 0x8C5B43) } },
        // The wall above the panel, left to right.
        { "house_insulation", new[] { R(790, 160, 150, 250, 0x56606A), R(790, 220, 150, 4, 0x3A424B), R(790, 280, 150, 4, 0x3A424B), R(790, 340, 150, 4, 0x3A424B), R(865, 160, 4, 250, 0x3A424B) } },
        { "house_photo", new[] { R(980, 190, 100, 140, 0x6B4A33), R(992, 202, 76, 116, 0xA3A8B0), R(992, 285, 76, 6, 0x4F6A80), R(1005, 250, 20, 56, 0x3A3F4A), R(1035, 262, 20, 44, 0x3A3F4A) } },
        { "house_floor_up", new[] { R(1110, 210, 90, 110, Brass), R(1122, 296, 20, 14, Dark), R(1142, 282, 20, 28, Dark), R(1162, 268, 20, 42, Dark), R(1148, 230, 6, 28, Dark), R(1140, 226, 22, 6, Dark) } },
        { "house_second_lock", new[] { R(1236, 200, 46, 60, Brass), R(1254, 218, 10, 22, 0x1E1A14), R(1236, 290, 46, 60, Brass), R(1254, 308, 10, 22, 0x1E1A14) } },
        { "house_radio", new[] { R(1350, 380, 290, 16, 0x4A3A2E), R(1590, 190, 5, 72, 0x8A8A8A), R(1380, 262, 220, 118, 0x5B5340), R(1396, 278, 90, 86, 0x2E2A22), R(1396, 294, 90, 4, 0x544C3B), R(1396, 310, 90, 4, 0x544C3B), R(1396, 326, 90, 4, 0x544C3B), R(1396, 342, 90, 4, 0x544C3B), R(1510, 284, 70, 30, 0x9B9276), R(1516, 330, 24, 24, 0x2E2A22), R(1550, 330, 24, 24, 0x2E2A22) } },
        { "house_alarm", new[] { R(1696, 226, 36, 24, Brass), R(1650, 250, 110, 80, 0x6E6F72), R(1672, 262, 30, 18, 0xB8863A), R(1672, 296, 66, 10, 0x3B3C40) } },
        { "house_medicine_cabinet", new[] { R(1800, 190, 120, 170, 0x8E948F), R(1808, 198, 104, 154, 0x9BA19B), R(1850, 230, 20, 70, Brick), R(1825, 255, 70, 20, Brick), R(1896, 262, 8, 24, 0x4A4A48) } },
        { "house_clinic", new[] { R(1990, 170, 10, 70, 0x4F6A80), R(1950, 240, 90, 120, 0xB8B2A0), R(1950, 240, 90, 26, 0x4F6A80), R(1991, 282, 8, 32, Brick), R(1979, 294, 32, 8, Brick), R(1962, 322, 24, 30, 0x8A8F94) } },
        { "house_air_filter", new[] { R(2060, 200, 100, 150, Steel), R(2074, 214, 72, 72, 0x2D343B), R(2086, 226, 48, 48, 0x48515A), R(2102, 242, 16, 16, 0x2D343B), R(2070, 320, 16, 8, 0xB8863A) } },
        // The table, left to right.
        { "house_rations_b", new[] { R(896, 1326, 150, 8, Shadow), R(900, 1300, 140, 26, 0x4B5058), R(912, 1256, 50, 46, 0x5F8A5A), R(968, 1256, 50, 46, 0xB09A70), R(912, 1248, 50, 10, 0x2E3238), R(968, 1248, 50, 10, 0x2E3238) } },
        { "house_veg_box", new[] { R(1066, 1330, 160, 8, Shadow), R(1070, 1270, 150, 60, Wood), R(1070, 1290, 150, 4, 0x4E3A27), R(1070, 1310, 150, 4, 0x4E3A27), R(1086, 1236, 18, 40, 0xB0703A), R(1110, 1230, 26, 44, Green), R(1140, 1240, 30, 34, Green), R(1182, 1240, 16, 34, 0xB0703A) } },
        { "house_hen_share", new[] { R(1256, 1330, 140, 8, Shadow), R(1260, 1306, 130, 24, 0xA39A82), R(1272, 1270, 32, 38, 0xD8CFB4), R(1310, 1270, 32, 38, 0xD8CFB4), R(1348, 1270, 32, 38, 0xD8CFB4) } },
        { "house_water_purifier", new[] { R(1426, 1330, 100, 8, Shadow), R(1430, 1300, 90, 30, 0x4A5560), R(1440, 1200, 70, 100, 0x7F9AB0), R(1456, 1186, 38, 14, 0x4A5560), R(1500, 1280, 20, 10, 0xA8884A) } },
        { "house_better_bed", new[] { R(1566, 1325, 180, 8, Shadow), R(1570, 1290, 170, 35, 0x7A5A68), R(1578, 1268, 154, 22, 0x8B6E78), R(1586, 1246, 138, 22, 0x5E4E5C), R(1600, 1226, 100, 20, 0x9A9AA8) } },
        { "house_strongbox", new[] { R(1776, 1330, 170, 8, Shadow), R(1780, 1250, 160, 80, 0x555D66), R(1780, 1250, 160, 22, 0x6A737D), R(1850, 1275, 22, 26, 0xA8884A), R(1822, 1236, 76, 14, 0x2E2A24) } },
    };

    /// <summary>The mean luma (0 to 255) of the evening plate behind each prop, measured at 1920 x 1080 (1280 x 1024 gives the same). The prop takes its light from it.</summary>
    private static readonly Dictionary<string, int> PlateLuma = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        { "house_draught_seals", 19 }, { "house_corner_flat", 61 }, { "house_plant", 35 }, { "house_insulation", 25 }, { "house_photo", 17 },
        { "house_floor_up", 9 }, { "house_second_lock", 10 }, { "house_radio", 3 }, { "house_alarm", 5 }, { "house_medicine_cabinet", 6 },
        { "house_clinic", 9 }, { "house_air_filter", 11 }, { "house_rations_b", 50 }, { "house_veg_box", 45 }, { "house_hen_share", 34 },
        { "house_water_purifier", 34 }, { "house_better_bed", 29 }, { "house_strongbox", 20 },
    };

    /// <summary>The measured plate luma behind the prop (0 when it has none).</summary>
    public static int PlateBehind(string upgradeId) => upgradeId != null && PlateLuma.TryGetValue(upgradeId, out int l) ? l : 0;

    /// <summary>The most a prop may out-shine the plate behind it, as seen on screen (the brief: 3 times; 2.4 keeps a margin).</summary>
    public const float LightRatio = 2.4f;

    /// <summary>The dark end of the screen draws a UI colour darker than its value: seen luma = 255 * (value / 255) ^ 1.2 (measured on the stills of 2026-11-27: radio 7.5 gave 3.8, medicine cabinet 15 gave 7).</summary>
    public const float ScreenGamma = 1.2f;

    /// <summary>The brightest a prop's colours may be (the first placeholder look: 0.8).</summary>
    public const float LightMax = 0.8f;

    /// <summary>The mean luma (0 to 255) of the prop's own colours, covered parts counted once.</summary>
    public static float MeanLuma(string upgradeId)
    {
        IReadOnlyList<PropRect> rects = Of(upgradeId);
        if (rects == null)
            return 0f;
        int[] b = Bounds(upgradeId);
        var luma = new float[b[2] * b[3]];
        var set = new bool[luma.Length];
        foreach (PropRect r in rects)
        {
            float l = 0.299f * ((r.Rgb >> 16) & 255) + 0.587f * ((r.Rgb >> 8) & 255) + 0.114f * (r.Rgb & 255);
            for (int y = r.Y; y < r.Y + r.H; y++)
                for (int x = r.X; x < r.X + r.W; x++)
                {
                    int i = (y - b[1]) * b[2] + (x - b[0]);
                    luma[i] = l;
                    set[i] = true;
                }
        }
        float sum = 0f;
        int n = 0;
        for (int i = 0; i < luma.Length; i++)
            if (set[i])
            {
                sum += luma[i];
                n++;
            }
        return n > 0 ? sum / n : 0f;
    }

    /// <summary>The factor on the prop's colours so it is seen at <see cref="LightRatio"/> times the plate luma behind it at most, and at most <see cref="LightMax"/>.</summary>
    public static float Light(string upgradeId)
    {
        float mean = MeanLuma(upgradeId);
        if (mean <= 0f || !PlateLuma.TryGetValue(upgradeId, out int plate))
            return LightMax;
        float value = 255f * (float)Math.Pow(LightRatio * plate / 255f, 1f / ScreenGamma); // the colour value that is seen as LightRatio times the plate
        return Math.Min(LightMax, value / mean);
    }

    /// <summary>The ids of every upgrade that has a prop.</summary>
    public static IEnumerable<string> Ids => Table.Keys;

    /// <summary>The rectangles of the prop of <paramref name="upgradeId"/> (back to front), or null when it has none.</summary>
    public static IReadOnlyList<PropRect> Of(string upgradeId) =>
        upgradeId != null && Table.TryGetValue(upgradeId, out PropRect[] rects) ? rects : null;

    /// <summary>The box (x, y, w, h in plate px) around the prop of <paramref name="upgradeId"/>; all zero when it has none.</summary>
    public static int[] Bounds(string upgradeId)
    {
        IReadOnlyList<PropRect> rects = Of(upgradeId);
        if (rects == null)
            return new int[4];
        int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
        foreach (PropRect r in rects)
        {
            x0 = Math.Min(x0, r.X);
            y0 = Math.Min(y0, r.Y);
            x1 = Math.Max(x1, r.X + r.W);
            y1 = Math.Max(y1, r.Y + r.H);
        }
        return new[] { x0, y0, x1 - x0, y1 - y0 };
    }

    /// <summary>True when the boxes (x, y, w, h) share any area (touching edges do not count).</summary>
    public static bool Overlap(int[] a, int[] b) =>
        a[0] < b[0] + b[2] && b[0] < a[0] + a[2] && a[1] < b[1] + b[3] && b[1] < a[1] + a[3];
}
