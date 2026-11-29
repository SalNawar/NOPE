using System;
using System.Collections.Generic;

/// <summary>
/// A closed solid's mesh (PaperSolid): its corners in metres (x right, y up
/// the page, z away from the viewer: 0 is the top face, the depth is the
/// bottom face), a normal, a texture point and a colour each, and its
/// triangles in three groups: Top (the top face: the print), Sides (the
/// walls: plain colour) and Under (the bottom face), so each group can show
/// its own texture (the print, none, the passport's cover).
/// </summary>
public sealed class SolidMesh
{
    /// <summary>The corners (metres).</summary>
    public readonly List<(float x, float y, float z)> Vertices = new List<(float x, float y, float z)>();

    /// <summary>Each corner's normal (metres, unit length).</summary>
    public readonly List<(float x, float y, float z)> Normals = new List<(float x, float y, float z)>();

    /// <summary>Each corner's texture point.</summary>
    public readonly List<(float u, float v)> Uvs = new List<(float u, float v)>();

    /// <summary>Each corner's colour (alpha 0: DocumentCel's bend never moves it).</summary>
    public readonly List<Rgba> Colours = new List<Rgba>();

    /// <summary>The top face's, the walls' and the bottom face's triangles.</summary>
    public readonly List<int> Top = new List<int>(), Sides = new List<int>(), Under = new List<int>();

    /// <summary>Adds a corner and returns its index.</summary>
    public int Add((float x, float y, float z) p, (float x, float y, float z) n, (float u, float v) uv, Rgba colour)
    {
        Vertices.Add(p);
        Normals.Add(n);
        Uvs.Add(uv);
        Colours.Add(colour);
        return Vertices.Count - 1;
    }
}

/// <summary>
/// The desk's documents as solid things (D82, Saleh 2026-11-28: "my dude just
/// make real 3d objects"): each rigid part is one closed slab, an outline
/// pushed down by its thickness, its print on its own top face (a texture
/// point per corner), never a separate layer. The passport is two slabs on a
/// hinge (Booklet). Engine-free, so it is tested headless (PaperSolidTests).
/// </summary>
public static class PaperSolid
{
    /// <summary>The points along each rounded corner (its two ends included).</summary>
    public const int CornerSteps = 6;

    /// <summary>
    /// The outline of the rectangle (<paramref name="x0"/>, <paramref name="y0"/>)
    /// to (<paramref name="x1"/>, <paramref name="y1"/>), counter-clockwise
    /// from the bottom right, its two bottom corners rounded by
    /// <paramref name="bottomRadius"/> and its two top corners by
    /// <paramref name="topRadius"/> (0: square), each at most half the shorter
    /// side.
    /// </summary>
    public static List<(float x, float y)> Outline(float x0, float y0, float x1, float y1, float bottomRadius, float topRadius)
    {
        float most = Math.Min(x1 - x0, y1 - y0) / 2f;
        float rb = Math.Max(0f, Math.Min(bottomRadius, most)), rt = Math.Max(0f, Math.Min(topRadius, most));
        var points = new List<(float x, float y)>();
        (float cx, float cy, float r, double start)[] corners =
        {
            (x1 - rb, y0 + rb, rb, -Math.PI / 2.0),
            (x1 - rt, y1 - rt, rt, 0.0),
            (x0 + rt, y1 - rt, rt, Math.PI / 2.0),
            (x0 + rb, y0 + rb, rb, Math.PI)
        };
        foreach ((float cx, float cy, float r, double start) in corners)
        {
            if (r <= 0f)
            {
                points.Add((cx, cy));
                continue;
            }
            for (int i = 0; i <= CornerSteps; i++)
            {
                double a = start + i * (Math.PI / 2.0) / CornerSteps;
                points.Add((cx + (float)(r * Math.Cos(a)), cy + (float)(r * Math.Sin(a))));
            }
        }
        return points;
    }

    /// <summary>
    /// A closed slab: <paramref name="outline"/> (convex, counter-clockwise,
    /// metres) from its top face (z 0) down to <paramref name="depth"/>. The
    /// top face takes <paramref name="top"/>'s texture point at each corner
    /// and <paramref name="topColour"/>'s colour; the bottom face
    /// <paramref name="under"/>'s and <paramref name="underColour"/>; each
    /// side wall is cut at <paramref name="cuts"/> (depths between 0 and
    /// <paramref name="depth"/>: the bands of a booklet's boards and page
    /// edges) and each band takes <paramref name="side"/>'s colour at its
    /// middle (x, y, z). A sheet that bends (documents-20: "behave like
    /// paper, not like cardboard") takes <paramref name="step"/> (metres:
    /// the longest edge of its outline; 0 keeps the outline as given) and
    /// <paramref name="rings"/> (its top and bottom faces cut into that many
    /// rings round the centre), so DocumentCel's bend has corners inside the
    /// faces to curve.
    /// </summary>
    public static SolidMesh Slab(IReadOnlyList<(float x, float y)> outline, float depth,
                                 Func<float, float, (float u, float v)> top, Func<float, float, Rgba> topColour,
                                 Func<float, float, (float u, float v)> under, Rgba underColour,
                                 IReadOnlyList<float> cuts, Func<float, float, float, Rgba> side,
                                 int rings = 1, float step = 0f)
    {
        var mesh = new SolidMesh();
        if (step > 0f)
            outline = Resample(outline, step);
        rings = Math.Max(1, rings);
        int n = outline.Count;
        float cx = 0f, cy = 0f;
        foreach ((float x, float y) p in outline)
        {
            cx += p.x;
            cy += p.y;
        }
        cx /= n;
        cy /= n;
        // the top face facing the viewer (-z), the bottom face facing the desk (+z): rings round the centre
        Face(mesh, mesh.Top, outline, cx, cy, 0f, -1f, rings, top, topColour);
        Face(mesh, mesh.Under, outline, cx, cy, depth, 1f, rings, under, (x, y) => underColour);
        // the walls, band by band
        var levels = new List<float> { 0f };
        if (cuts != null)
            foreach (float c in cuts)
                if (c > 0f && c < depth)
                    levels.Add(c);
        levels.Add(depth);
        levels.Sort();
        for (int i = 0; i < n; i++)
        {
            (float ax, float ay) = outline[i];
            (float bx, float by) = outline[(i + 1) % n];
            float dx = bx - ax, dy = by - ay, length = (float)Math.Sqrt(dx * dx + dy * dy);
            if (length <= 1e-9f)
                continue;
            (float x, float y, float z) normal = (dy / length, -dx / length, 0f); // counter-clockwise: the outside is on the right
            for (int k = 0; k + 1 < levels.Count; k++)
            {
                float z0 = levels[k], z1 = levels[k + 1];
                Rgba c = side((ax + bx) / 2f, (ay + by) / 2f, (z0 + z1) / 2f);
                int v = mesh.Add((ax, ay, z0), normal, (0.5f, 0.5f), c);
                mesh.Add((bx, by, z0), normal, (0.5f, 0.5f), c);
                mesh.Add((bx, by, z1), normal, (0.5f, 0.5f), c);
                mesh.Add((ax, ay, z1), normal, (0.5f, 0.5f), c);
                Tri(mesh.Sides, v, v + 1, v + 2);
                Tri(mesh.Sides, v, v + 2, v + 3);
            }
        }
        return mesh;
    }

    /// <summary>
    /// The passport as solid parts (D82: "the passport is a hinged booklet of
    /// solid parts"), for a spread <paramref name="width"/> by
    /// <paramref name="height"/> metres (centre origin) whose spine lies at
    /// <paramref name="spine"/> (y), each half <paramref name="half"/> deep,
    /// its outer corners rounded by <paramref name="radius"/>:
    /// Back (the back board and its pages under the data page, in the
    /// spread's frame: y from the bottom edge to the spine, z from 0 down to
    /// the half's depth) and Front (the front board and its pages, in the
    /// hinge's frame: the hinge axis runs along x through the spine at the
    /// top of the pages; shut, at turn 0, it lies over the data page, y from
    /// minus the visa page's height to 0, z from minus the half's depth up to
    /// 0, its inside (the visa page) at z 0 facing the data page, its cover
    /// at the top). Turned 180 degrees about x it lies open over the visa
    /// page. Texture points: each part's pages on the spread's (0 to 1 over
    /// the spread, v up the page); the Front's cover (its Under group) on its
    /// own (0 to 1 over the shut cover, v up toward the spine; white: the
    /// cover's texture carries its colour). The page
    /// edges take <paramref name="pages"/> and <paramref name="line"/> in
    /// bands, the boards and the spine <paramref name="board"/>; the printed
    /// pages darken toward the gutter (<paramref name="gutter"/>: their tint
    /// at the spine, white away from it). The Front gets
    /// <paramref name="frontRings"/> rings and edges of at most
    /// <paramref name="frontStep"/> metres (Slab), so its pages can bend as
    /// they turn (paper-flex-2).
    /// </summary>
    public static (SolidMesh back, SolidMesh front) Booklet(float width, float height, float spine, float half, float radius,
                                                             Rgba board, Rgba pages, Rgba line, Rgba gutter, int frontRings = 1, float frontStep = 0f)
    {
        float hw = width / 2f, hh = height / 2f, visa = hh - spine;
        float boardDepth = Math.Min(half * 0.2f, 0.001f);
        (float u, float v) Spread(float x, float y) => (x / width + 0.5f, y / height + 0.5f);
        Rgba Page(float y, float edge) => Mix(gutter, new Rgba(1f, 1f, 1f, 0f), Math.Min(1f, Math.Abs(edge - y) / (height * 0.12f)));
        var cuts = new List<float>();
        const int Bands = 8;
        for (int k = 0; k <= Bands; k++)
            cuts.Add(boardDepth + (half - 2f * boardDepth) * k / Bands);
        Rgba Edge(float z, bool boardAtBottom)
        {
            bool isBoard = boardAtBottom ? z > half - boardDepth : z < boardDepth;
            if (isBoard)
                return board;
            int band = (int)((z - boardDepth) / Math.Max(1e-6f, half - 2f * boardDepth) * Bands);
            return band % 2 == 0 ? pages : line;
        }
        // the back: its board at its bottom, its spine wall the board's colour
        SolidMesh back = Slab(Outline(-hw, -hh, hw, spine, radius, 0f), half,
                              Spread, (x, y) => Page(y, spine),
                              Spread, board, cuts,
                              (x, y, z) => Math.Abs(y - spine) < 1e-6f ? board : Edge(z, true));
        // the front: built open over the visa page (frame: hinge axis at y 0, z 0), then turned to its shut pose (y, z) -> (-y, -z)
        SolidMesh open = Slab(Outline(-hw, 0f, hw, visa, 0f, radius), half,
                              (x, y) => Spread(x, y + spine), (x, y) => Page(y, 0f),
                              (x, y) => (x / width + 0.5f, 1f - y / Math.Max(1e-6f, visa)), new Rgba(1f, 1f, 1f, 0f), cuts,
                              (x, y, z) => Math.Abs(y) < 1e-6f ? board : Edge(z, true), frontRings, frontStep);
        var front = new SolidMesh();
        for (int i = 0; i < open.Vertices.Count; i++)
        {
            (float x, float y, float z) p = open.Vertices[i], nrm = open.Normals[i];
            front.Add((p.x, -p.y, -p.z), (nrm.x, -nrm.y, -nrm.z), open.Uvs[i], open.Colours[i]);
        }
        front.Top.AddRange(open.Top);
        front.Sides.AddRange(open.Sides);
        front.Under.AddRange(open.Under);
        return (back, front);
    }

    /// <summary>
    /// True when every edge of <paramref name="mesh"/> (its corners welded by
    /// place, to a micron) is shared by exactly two of its triangles: the
    /// solid is closed, with no hole and no loose face.
    /// </summary>
    public static bool IsClosed(SolidMesh mesh)
    {
        var count = new Dictionary<((long, long, long), (long, long, long)), int>();
        foreach (List<int> group in new[] { mesh.Top, mesh.Sides, mesh.Under })
            for (int t = 0; t + 2 < group.Count; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    (long, long, long) a = Key(mesh.Vertices[group[t + e]]), b = Key(mesh.Vertices[group[t + (e + 1) % 3]]);
                    if (a.Equals(b))
                        return false;
                    var edge = Compare(a, b) < 0 ? (a, b) : (b, a);
                    count[edge] = count.TryGetValue(edge, out int c) ? c + 1 : 1;
                }
        foreach (int c in count.Values)
            if (c != 2)
                return false;
        return count.Count > 0;
    }

    /// <summary>The least and the most corner of <paramref name="mesh"/>'s corners turned <paramref name="degrees"/> about the x axis ((y, z) to (y cos - z sin, y sin + z cos), the hinge's turn) and moved by <paramref name="dy"/>, <paramref name="dz"/>.</summary>
    public static ((float x, float y, float z) min, (float x, float y, float z) max) Bounds(SolidMesh mesh, float degrees = 0f, float dy = 0f, float dz = 0f)
    {
        double a = degrees * Math.PI / 180.0;
        float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
        (float x, float y, float z) min = (float.MaxValue, float.MaxValue, float.MaxValue), max = (float.MinValue, float.MinValue, float.MinValue);
        foreach ((float x, float y, float z) p in mesh.Vertices)
        {
            float y = p.y * c - p.z * s + dy, z = p.y * s + p.z * c + dz;
            min = (Math.Min(min.x, p.x), Math.Min(min.y, y), Math.Min(min.z, z));
            max = (Math.Max(max.x, p.x), Math.Max(max.y, y), Math.Max(max.z, z));
        }
        return (min, max);
    }

    /// <summary>The overlap (metres) of two boxes along their least overlapping axis: 0 or less when they do not pass into each other.</summary>
    public static float Overlap(((float x, float y, float z) min, (float x, float y, float z) max) a, ((float x, float y, float z) min, (float x, float y, float z) max) b) =>
        Math.Min(Math.Min(Math.Min(a.max.x, b.max.x) - Math.Max(a.min.x, b.min.x), Math.Min(a.max.y, b.max.y) - Math.Max(a.min.y, b.min.y)),
                 Math.Min(a.max.z, b.max.z) - Math.Max(a.min.z, b.min.z));

    /// <summary>One flat face of a slab at <paramref name="z"/> (normal z <paramref name="facing"/>): a fan from the centre to the first of <paramref name="rings"/> rings, then a band of quads between each ring and the next; wound to face the viewer for -1, the desk for 1.</summary>
    private static void Face(SolidMesh mesh, List<int> into, IReadOnlyList<(float x, float y)> outline, float cx, float cy, float z, float facing, int rings,
                             Func<float, float, (float u, float v)> uv, Func<float, float, Rgba> colour)
    {
        int n = outline.Count;
        int centre = mesh.Add((cx, cy, z), (0f, 0f, facing), uv(cx, cy), colour(cx, cy));
        int inner = -1;
        for (int k = 1; k <= rings; k++)
        {
            float f = (float)k / rings;
            int ring = mesh.Vertices.Count;
            foreach ((float x, float y) p in outline)
            {
                float x = cx + (p.x - cx) * f, y = cy + (p.y - cy) * f;
                mesh.Add((x, y, z), (0f, 0f, facing), uv(x, y), colour(x, y));
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                if (inner < 0)
                {
                    if (facing < 0f)
                        Tri(into, centre, ring + i, ring + j);
                    else
                        Tri(into, centre, ring + j, ring + i);
                }
                else if (facing < 0f)
                {
                    Tri(into, inner + i, ring + i, ring + j);
                    Tri(into, inner + i, ring + j, inner + j);
                }
                else
                {
                    Tri(into, inner + i, ring + j, ring + i);
                    Tri(into, inner + i, inner + j, ring + j);
                }
            }
            inner = ring;
        }
    }

    /// <summary>The outline with points put along each edge so no edge is longer than <paramref name="step"/> metres (its own points kept).</summary>
    public static List<(float x, float y)> Resample(IReadOnlyList<(float x, float y)> outline, float step)
    {
        var points = new List<(float x, float y)>();
        for (int i = 0; i < outline.Count; i++)
        {
            (float ax, float ay) = outline[i];
            (float bx, float by) = outline[(i + 1) % outline.Count];
            float length = (float)Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            int parts = Math.Max(1, (int)Math.Ceiling(length / step));
            for (int k = 0; k < parts; k++)
                points.Add((ax + (bx - ax) * k / parts, ay + (by - ay) * k / parts));
        }
        return points;
    }

    private static void Tri(List<int> into, int a, int b, int c)
    {
        into.Add(a);
        into.Add(b);
        into.Add(c);
    }

    private static Rgba Mix(Rgba a, Rgba b, float t) =>
        new Rgba(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);

    private static (long, long, long) Key((float x, float y, float z) p) =>
        ((long)Math.Round(p.x * 1e6), (long)Math.Round(p.y * 1e6), (long)Math.Round(p.z * 1e6));

    private static int Compare((long, long, long) a, (long, long, long) b) =>
        a.Item1 != b.Item1 ? a.Item1.CompareTo(b.Item1) : a.Item2 != b.Item2 ? a.Item2.CompareTo(b.Item2) : a.Item3.CompareTo(b.Item3);
}
