using System;
using System.Collections.Generic;

/// <summary>
/// Where the painted object of an owned house upgrade stands in the Home room
/// (Saleh 2026-11-13, "close all feedback"; final_1111 E2E_VERDICT: a bought
/// upgrade left the room bare). Each object is a painted sprite
/// (Resources/HomeProps/&lt;upgrade id&gt;), already dimmed to sit in the evening
/// plate's light. Its box is in the pixels of the 2560 x 1440 plate (D62), so it
/// stays on its spot at any aspect. Every box clears the bed, the sleep panel,
/// the HUD and the TV. Pure data: the UI draws it (HomeUIController.ShowProps).
/// </summary>
public static class HomeProps
{
    /// <summary>The evening plate's width in px.</summary>
    public const int PlateW = 2560;

    /// <summary>The evening plate's height in px.</summary>
    public const int PlateH = 1440;

    /// <summary>Boxes (x, y, w, h in plate px) no prop may touch: the sleep panel, the bed, the chair, the TV and crate, the HUD bar, the cheats line, the Night Slots Continue button as a 5:4 frame draws it (measured on the 1280x1024 still, 2026-11-28).</summary>
    public static readonly int[][] KeepOut =
    {
        new[] { 740, 440, 1130, 600 },
        new[] { 1330, 730, 1060, 330 },
        new[] { 1965, 1035, 440, 260 },
        new[] { 700, 750, 350, 480 },
        new[] { 0, 0, 2560, 100 },
        new[] { 0, 1370, 700, 70 },
        new[] { 1830, 1330, 330, 75 },
    };

    /// <summary>The bed's click box (x, y, w, h in plate px): the whole bed on the evening plate that a 5:4 frame still shows (the sleep prompt lies left of it since 2026-11-28). A click here ends the night.</summary>
    public static readonly int[] Bed = { 1340, 740, 840, 270 };

    /// <summary>The plate part a 5:4 frame still shows (plate px): x from 380 to 2180.</summary>
    public static readonly int[] SafeX = { 380, 2180 };

    private static readonly Dictionary<string, int[]> Table = new Dictionary<string, int[]>(StringComparer.Ordinal)
    {
        // The window sill (seals, plant) and the radiator top (cushion), left.
        { "house_draught_seals", new[] { 395, 734, 205, 36 } },
        { "house_corner_flat", new[] { 390, 806, 200, 56 } },
        { "house_plant", new[] { 615, 666, 80, 108 } },
        // The wall above the panel, left to right; each stands on the wall shelf (its bottom is ShelfY).
        { "house_insulation", new[] { 800, 146, 145, 258 } },
        { "house_photo", new[] { 964, 217, 125, 187 } },
        { "house_floor_up", new[] { 1108, 306, 156, 98 } },
        { "house_second_lock", new[] { 1284, 235, 58, 169 } },
        { "house_radio", new[] { 1361, 200, 267, 204 } },
        { "house_alarm", new[] { 1648, 253, 97, 151 } },
        { "house_medicine_cabinet", new[] { 1764, 235, 150, 169 } },
        { "house_clinic", new[] { 1934, 182, 96, 222 } },
        { "house_air_filter", new[] { 2050, 208, 120, 196 } },
        // The table, left to right (moved 110 px left on 2026-11-28 so the strongbox clears the Continue button at 5:4).
        { "house_rations_b", new[] { 700, 1235, 175, 151 } },
        { "house_veg_box", new[] { 891, 1270, 193, 112 } },
        { "house_hen_share", new[] { 1100, 1297, 164, 83 } },
        { "house_water_purifier", new[] { 1280, 1188, 117, 202 } },
        { "house_better_bed", new[] { 1413, 1274, 199, 108 } },
        { "house_strongbox", new[] { 1628, 1253, 199, 131 } },
    };

    /// <summary>The upgrades whose props stand on the wall shelf above the sleep panel.</summary>
    private static readonly HashSet<string> OnWall = new HashSet<string>(StringComparer.Ordinal)
    {
        "house_insulation", "house_photo", "house_floor_up", "house_second_lock", "house_radio",
        "house_alarm", "house_medicine_cabinet", "house_clinic", "house_air_filter",
    };

    /// <summary>The plate y of the wall shelf's top face: the bottom of every wall prop.</summary>
    public const int ShelfY = 404;

    /// <summary>The wall shelf's thickness in plate px.</summary>
    public const int ShelfH = 22;

    /// <summary>How far a wall prop's ledge reaches past the prop on each side, so the ledges of neighbours (about 20 px apart) meet in one line.</summary>
    public const int ShelfPad = 10;

    /// <summary>True when the prop of <paramref name="upgradeId"/> stands on the wall shelf.</summary>
    public static bool OnShelf(string upgradeId) => upgradeId != null && OnWall.Contains(upgradeId);

    /// <summary>The ledge (x, y, w, h in plate px) under a wall prop; all zero for any other prop.</summary>
    public static int[] Ledge(string upgradeId)
    {
        if (!OnShelf(upgradeId))
            return new int[4];
        int[] b = Bounds(upgradeId);
        return new[] { b[0] - ShelfPad, ShelfY, b[2] + 2 * ShelfPad, ShelfH };
    }

    /// <summary>
    /// The contact shadow (x, y, w, h in plate px) of a prop: a flat oval centred on its base, 16 px high on the shelf and 26 px high on the table.
    /// All zero for an upgrade with no prop.
    /// </summary>
    public static int[] Shadow(string upgradeId)
    {
        int[] b = Bounds(upgradeId);
        if (b[2] == 0)
            return b;
        bool shelf = OnShelf(upgradeId);
        int h = shelf ? 16 : 26, w = shelf ? b[2] * 9 / 10 : b[2] * 21 / 20;
        return new[] { b[0] + (b[2] - w) / 2, b[1] + b[3] - h / 2 - 2, w, h };
    }

    /// <summary>The ids of every upgrade that has a prop.</summary>
    public static IEnumerable<string> Ids => Table.Keys;

    /// <summary>The box (x, y, w, h in plate px) of the prop of <paramref name="upgradeId"/>; all zero when it has none.</summary>
    public static int[] Bounds(string upgradeId) =>
        upgradeId != null && Table.TryGetValue(upgradeId, out int[] box) ? (int[])box.Clone() : new int[4];

    /// <summary>True when the boxes (x, y, w, h) share any area (touching edges do not count).</summary>
    public static bool Overlap(int[] a, int[] b) =>
        a[0] < b[0] + b[2] && b[0] < a[0] + a[2] && a[1] < b[1] + b[3] && b[1] < a[1] + a[3];
}
