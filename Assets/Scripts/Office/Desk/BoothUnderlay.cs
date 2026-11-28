using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The painted booth's two closing surfaces (the night pops, 2026-10-28; the
/// director's review, "close the void behind the counter" and "the 5:4 frame
/// shows a grey grid floor"), laid by the office binder under the painted desk:
/// <list type="bullet">
/// <item>The counter's floor: a plate behind the counter that lies just under
/// the office eye's sight line over the bars' foot (the counter's back edge),
/// from the bars to the hall's painted canvas. The office view never sees it
/// (the counter hides all below that line); every pose above that eye (the
/// reading toggle's path and the reading view) sees it where it looked past the
/// canvas's lower edge into the hall's floor extension (the grey grid: the
/// AnimeHall's "Hall Foreground Floor", NOPE/Hall Foreground Floor) and the
/// office camera's clear colour (the black void).</item>
/// <item>The desk's front apron: a panel under the desk's front edge, down past
/// the frame's bottom, which a taller frame (16:10, 5:4) shows below the desk,
/// where it showed the same floor extension.</item>
/// <item>The desk's well floor (Saleh 2026-10-28: "things have these black
/// visual glitches as the camera move"): a flat plate under the whole desk
/// top. The shell's well is wider than the mat (gaps of 1 to 7 cm at the mat's
/// far edge and both sides), and the desk top has holes behind the PC and in
/// the deal tray's paper slot. A view from above looked down through them to
/// the clear colour: the black band above the slot and the strips beside the
/// mat in the reading view, thin lines along the mat in the office view. The
/// plate lies under the desk top's lowest surface, so no desk part is ever
/// behind it; it shows only through those gaps, in their shadow tone.</item>
/// </list>
/// All are painted flat in the booth's tones (NOPE/Desk Painted, so they take
/// the hour's light as the desk does), cast no shadow and take no clicks.
/// </summary>
public sealed class BoothUnderlay : MonoBehaviour
{
    /// <summary>The office eye the counter's floor hides from (the art office camera's position; HallForegroundFloor.referenceCameraPosition).</summary>
    public static readonly Vector3 OfficeEye = new Vector3(0f, 2.16f, -2.62f);

    /// <summary>How far under the eye's sight line over the bars' foot the counter's floor lies (m): the camera's breathing never shows it at rest.</summary>
    public const float Margin = 0.03f;

    /// <summary>Where the counter's floor ends (world z, m): just before the hall's painted canvas (the AnimeHall's registered layers, about z 17.0 at the sight line's height), so it never draws over the canvas past it.</summary>
    public const float FloorEnd = 16.9f;

    /// <summary>The desk's front apron (world, m): its plane just behind the desk's front edge face (z about -1.31), its top behind that face, its bottom under the lowest ray of a 5:4 office frame (y 0.49), with room for the gradient to darken inside the frame (a bottom far below it left the visible part one flat tone).</summary>
    public const float ApronZ = -1.27f, ApronTop = 1.02f, ApronBottom = 0.3f, ApronHalfWidth = 3f;

    /// <summary>The hall floor's tone and the counter's shade at its foot (sRGB): the up-facing plate shows about 1.5 times brighter under the hour's light, so the far end lands on the painted floor's (85, 71, 53) just above the counter (the office still, day 1).</summary>
    private static readonly Color32 FloorFar = new Color32(56, 48, 38, 255), FloorNear = new Color32(45, 37, 29, 255);

    /// <summary>The skirt's tones (sRGB) from its foot (v 0) to its lip (v 1): the shade of the floor, then the render of the old apron's rows up through the face's tone at the lip (calibrated on the 5:4 office still: the face renders 88 47 27 at the lip, 72 39 19 at the old seam, 26 14 6 at the frame's foot).</summary>
    private static readonly (float v, Color32 colour)[] SkirtStops =
    {
        (0f, new Color32(20, 12, 6, 255)), (0.3f, new Color32(27, 15, 7, 255)), (0.486f, new Color32(38, 23, 11, 255)),
        (0.655f, new Color32(50, 31, 14, 255)), (0.857f, new Color32(74, 43, 21, 255)), (1f, new Color32(90, 52, 30, 255)),
    };

    /// <summary>The gaps' shadow tone (sRGB): the desk's ink-line brown; the up-facing plate shows about 1.5 times brighter under the hour's light.</summary>
    private static readonly Color32 WellShadow = new Color32(24, 15, 9, 255);

    /// <summary>How far the skirt hangs in front of the desk front face (m; a larger gap drew the shader's edge line along its top) where its top lies (world y, m: just under the desk's lip at about 1.145, so the lip's ink line stays above it) and how far its foot leans toward the eye per metre of drop (tan 25 degrees, measured: the face leans about 0.42; a lifted paper lies parallel to the image plane, 8 cm nearer, so it stays in front of the skirt).</summary>
    private const float SkirtGap = 0.01f, SkirtTop = 1.14f, SkirtLean = 0.46f;

    /// <summary>
    /// The lip cover (office-54-patch-band; measured at 1280x1024 by hiding the renderers over one pixel, nearest first): the desk top's
    /// lower nosing (DeskShell, y 1.065 to 1.087, 1.2 cm proud of z -1.528) stands nearer the eye than the skirt, so the skirt cannot
    /// hide its four lighter tile patches (rows 836 to 852). A strip parallel to the skirt (same normal, so the same hour's light) lies
    /// <see cref="LipCoverZ"/> at <see cref="LipCoverY"/> in front of the nosing, from <see cref="LipCoverFoot"/> to <see cref="LipCoverTop"/>
    /// (world y), and wears the skirt's tone on each sight line through it. A paper lifted to read lies 8 cm or more in front of the lip, so it stays in front of it.
    /// </summary>
    private const float LipCoverZ = -1.54f, LipCoverY = 1.08f, LipCoverFoot = 1.04f, LipCoverTop = 1.12f;

    private const string PaintedShader = "NOPE/Desk Painted";

    /// <summary>Lays the surfaces under <paramref name="desk"/> (once; again replaces them). <paramref name="bars"/> is the booth's bars (their bounds give the bars' foot); without them the counter's floor is not laid.</summary>
    public static BoothUnderlay Install(Transform desk, Renderer bars)
    {
        if (desk == null)
            return null;
        Transform old = desk.Find("BoothUnderlay");
        if (old != null)
            Destroy(old.gameObject);
        var root = new GameObject("BoothUnderlay");
        root.transform.SetParent(desk, false);
        var underlay = root.AddComponent<BoothUnderlay>();
        Shader shader = Shader.Find(PaintedShader);
        if (shader == null)
            return underlay;
        if (bars != null)
        {
            Bounds b = bars.bounds;
            var foot = new Vector3(0f, b.min.y, b.min.z);
            float slope = (foot.y - OfficeEye.y) / (foot.z - OfficeEye.z);
            float nearY = foot.y - Margin;
            float farY = nearY + slope * (FloorEnd - foot.z);
            var floor = new[]
            {
                new Vector3(-8f, nearY, foot.z), new Vector3(8f, nearY, foot.z),
                new Vector3(-60f, farY, FloorEnd), new Vector3(60f, farY, FloorEnd),
            };
            Surface(root.transform, "Counter floor", floor, Gradient(FloorNear, FloorFar), shader);
        }
        // The face leans (its foot nearer the eye, as the booth's front does: parallel to the sight's image plane), so the skirt leans with it: a vertical one crossed the face a quarter of the way down (measured on the 5:4 still).
        float topZ = ApronZ - SkirtGap, footZ = topZ - (SkirtTop - ApronBottom) * SkirtLean;
        var apron = new[]
        {
            new Vector3(-ApronHalfWidth, ApronBottom, footZ), new Vector3(ApronHalfWidth, ApronBottom, footZ),
            new Vector3(-ApronHalfWidth, SkirtTop, topZ), new Vector3(ApronHalfWidth, SkirtTop, topZ),
        };
        Surface(root.transform, "Desk front skirt", apron, SkirtPaint(), shader);
        var cover = new[]
        {
            new Vector3(-ApronHalfWidth, LipCoverFoot, CoverZ(LipCoverFoot)), new Vector3(ApronHalfWidth, LipCoverFoot, CoverZ(LipCoverFoot)),
            new Vector3(-ApronHalfWidth, LipCoverTop, CoverZ(LipCoverTop)), new Vector3(ApronHalfWidth, LipCoverTop, CoverZ(LipCoverTop)),
        };
        Surface(root.transform, "Desk lip cover", cover, Gradient(SkirtSeenThrough(cover[0]), SkirtSeenThrough(cover[2])), shader);
        // The desk's well floor: DeskPaintedMap's numbers (measured on the bake's meshes).
        float y = DeskPaintedMap.WellFloorY;
        for (int i = 0; i < DeskPaintedMap.WellFloor.Length; i++)
        {
            (float x0, float z0, float x1, float z1) = DeskPaintedMap.WellFloor[i];
            var plate = new[] { new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1) };
            Surface(root.transform, i == 0 ? "Desk well floor" : "Desk well floor (left back)", plate, Gradient(WellShadow, WellShadow), shader);
        }
        return underlay;
    }

    /// <summary>A quad at the world corners (near left, near right, far left, far right; v runs near to far), drawn both sides.</summary>
    private static void Surface(Transform parent, string name, Vector3[] world, Texture2D paint, Shader shader)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        go.transform.localScale = Vector3.one;
        Matrix4x4 toLocal = go.transform.worldToLocalMatrix;
        var mesh = new Mesh { name = name };
        var local = new Vector3[4];
        for (int i = 0; i < 4; i++)
            local[i] = toLocal.MultiplyPoint3x4(world[i]);
        mesh.vertices = local;
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        var material = new Material(shader) { name = name + " (runtime)" };
        material.SetTexture("_BaseMap", paint);
        material.SetFloat("_Cull", (float)CullMode.Off);
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    /// <summary>The lip cover's z at world height <paramref name="y"/>: its plane leans like the skirt.</summary>
    private static float CoverZ(float y) => LipCoverZ + (y - LipCoverY) * SkirtLean;

    /// <summary>The skirt's tone (no grain) on the sight line from the office eye through <paramref name="p"/>: what the skirt would show there.</summary>
    private static Color32 SkirtSeenThrough(Vector3 p)
    {
        float topZ = ApronZ - SkirtGap, dy = p.y - OfficeEye.y, dz = p.z - OfficeEye.z;
        // eye + t * (p - eye) meets the skirt plane z = topZ + (y - SkirtTop) * SkirtLean
        float t = (topZ + (OfficeEye.y - SkirtTop) * SkirtLean - OfficeEye.z) / (dz - SkirtLean * dy);
        float y = OfficeEye.y + t * dy;
        return SkirtShade(Mathf.Clamp01((y - ApronBottom) / (SkirtTop - ApronBottom)));
    }

    /// <summary>The skirt's tone at <paramref name="v"/> (0 at its foot, 1 at its lip) between <see cref="SkirtStops"/>.</summary>
    private static Color32 SkirtShade(float v)
    {
        int k = 1;
        while (k < SkirtStops.Length - 1 && v > SkirtStops[k].v)
            k++;
        return Color32.Lerp(SkirtStops[k - 1].colour, SkirtStops[k].colour, Mathf.InverseLerp(SkirtStops[k - 1].v, SkirtStops[k].v, v));
    }

    /// <summary>The skirt's paint (sRGB, v 0 at its foot): the floor's shade up through the face's tone at the lip, with faint horizontal grain so it reads as wood and not as a flat fill.</summary>
    private static Texture2D SkirtPaint()
    {
        const int W = 128, H = 64;
        var texture = new Texture2D(W, H, TextureFormat.RGBA32, false, false) { name = "BoothUnderlay skirt paint", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var pixels = new Color32[W * H];
        for (int y = 0; y < H; y++)
        {
            float v = y / (H - 1f);
            Color32 shade = SkirtShade(v);
            for (int x = 0; x < W; x++)
            {
                float u = x / (W - 1f);
                float grain = 1f + 0.07f * (0.5f * Mathf.Sin(v * 90f + 2f * Mathf.Sin(u * 7f)) + 0.5f * Mathf.Sin(v * 37f + u * 3f));
                pixels[y * W + x] = new Color32((byte)Mathf.Min(255f, shade.r * grain), (byte)Mathf.Min(255f, shade.g * grain), (byte)Mathf.Min(255f, shade.b * grain), 255);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    /// <summary>A 1x32 paint from <paramref name="from"/> (v 0) to <paramref name="to"/> (v 1), sRGB, clamped.</summary>
    private static Texture2D Gradient(Color32 from, Color32 to)
    {
        var texture = new Texture2D(1, 32, TextureFormat.RGBA32, false, false) { name = "BoothUnderlay paint", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var pixels = new Color32[32];
        for (int i = 0; i < 32; i++)
            pixels[i] = Color32.Lerp(from, to, i / 31f);
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
