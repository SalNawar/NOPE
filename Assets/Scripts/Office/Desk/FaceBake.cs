using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Bakes a document's print onto its own surface (D82, Saleh 2026-11-28:
/// "still you have these thin documents that clip through itself ... my dude
/// just make real 3d objects"): the printed parts lying on a frame (a paper's
/// sheet, a passport cover's hinge) are drawn into one texture, which the
/// solid's top face shows; the parts themselves are never drawn to the screen
/// (forceRenderingOff), only their boxes take the pointer. The camera is an
/// orthographic one over the frame's face, looking down its +z (the sheet's
/// +z runs away from the viewer), so every part lands on the texture where it
/// lies on the face, in its own drawing order (the deeper part first: the
/// PaperLayers order). The parts keep their world places, so a shader that
/// reads them (the UV torch's cone) still sees the real desk. The desk
/// light is left out (the solid's own cel shader lights the face once).
/// </summary>
public static class FaceBake
{
    private static readonly int DeskLightTintId = Shader.PropertyToID("_DeskLightTint");
    private static readonly int ScreenParamsId = Shader.PropertyToID("_ScreenParams");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

    /// <summary>How far in front of the face the bake's eye stands (metres in the frame) and how deep it sees (a part a centimetre over the face still prints).</summary>
    private const float Eye = 0.05f, Near = 0.01f, Far = 0.1f;

    /// <summary>A sprite's mesh (its own corners and texture points), made once per sprite.</summary>
    private static readonly Dictionary<Sprite, Mesh> SpriteMeshes = new Dictionary<Sprite, Mesh>();

    private static readonly List<(float z, int queue, int order, int index, Renderer part)> Order = new List<(float, int, int, int, Renderer)>();

    /// <summary>A part's materials (reused: a bake allocates nothing).</summary>
    private static readonly List<Material> Materials = new List<Material>();

    private static Mesh _quad;
    private static Material _flat;

    /// <summary>URP's lit shader (found once): a part in it bakes in the flat material instead.</summary>
    private static Shader _lit;

    /// <summary>A unit quad facing the bake's eye (-z), its texture over it: the face art's and a cover's ground, made once.</summary>
    public static Mesh Quad
    {
        get
        {
            if (_quad != null)
                return _quad;
            _quad = new Mesh
            {
                name = "FaceBakeQuad",
                hideFlags = HideFlags.DontSave,
                vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            return _quad;
        }
    }

    /// <summary>The unlit see-through material the face art, a cover's ground and the photo's sprites bake in: a copy of <paramref name="seal"/>'s (the form's seal material: URP Unlit, see-through, _BaseMap and _BaseColor), made once.</summary>
    public static Material Flat(Material seal)
    {
        if (_flat == null && seal != null)
            _flat = new Material(seal) { name = "FaceBake_Flat", hideFlags = HideFlags.DontSave };
        return _flat;
    }

    /// <summary>
    /// <paramref name="texture"/> sized for a face <paramref name="size"/>
    /// metres (its long side <paramref name="longSide"/> texels), mipmapped and
    /// trilinear (it is read small in the office view and large in a lift):
    /// the same one while it fits, else a new one (the old released).
    /// </summary>
    public static RenderTexture Texture(RenderTexture texture, Vector2 size, int longSide, string name)
    {
        float most = Mathf.Max(size.x, size.y, 1e-4f);
        int w = Mathf.Clamp(Mathf.RoundToInt(longSide * size.x / most), 16, 4096), h = Mathf.Clamp(Mathf.RoundToInt(longSide * size.y / most), 16, 4096);
        if (texture != null && texture.width == w && texture.height == h)
            return texture;
        if (texture != null)
        {
            texture.Release();
            Object.Destroy(texture);
        }
        var desc = new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 0) { sRGB = true, useMipMap = true, autoGenerateMips = true, msaaSamples = 1 };
        return new RenderTexture(desc) { name = name, filterMode = FilterMode.Trilinear, anisoLevel = 8, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
    }

    /// <summary>The renderers under <paramref name="frame"/> that print on it (every one but those under <paramref name="skip"/> and <paramref name="skipToo"/>), switched off for the screen, into <paramref name="into"/> (each frame: no allocation).</summary>
    public static void Parts(Transform frame, List<Renderer> into, Transform skip, Transform skipToo)
    {
        into.Clear();
        frame.GetComponentsInChildren(true, into);
        for (int i = into.Count - 1; i >= 0; i--)
        {
            Renderer r = into[i];
            bool skipped = (skip != null && r.transform.IsChildOf(skip)) || (skipToo != null && r.transform.IsChildOf(skipToo));
            if (skipped || !(r is MeshRenderer || r is SpriteRenderer))
            {
                into.RemoveAt(i);
                continue;
            }
            r.forceRenderingOff = true;
        }
    }

    /// <summary>
    /// Records into <paramref name="cmd"/> (cleared first) the bake of
    /// <paramref name="parts"/> (drawn where they lie; those switched off or
    /// inactive are left out) over <paramref name="area"/> of
    /// <paramref name="frame"/>'s face (its local x and y) into
    /// <paramref name="target"/>: cleared, then
    /// <paramref name="art"/> over the whole area (null: none) in
    /// <paramref name="flat"/> (an unlit see-through material taking _BaseMap
    /// and _BaseColor) tinted <paramref name="tint"/>, then the parts deepest
    /// first. Sprites are drawn in <paramref name="flat"/> too.
    /// </summary>
    public static void Record(CommandBuffer cmd, RenderTexture target, Transform frame, Rect area,
                              Texture art, Color tint, Material flat, List<Renderer> parts, MaterialPropertyBlock block)
    {
        Mesh quad = Quad;
        cmd.Clear();
        cmd.SetRenderTarget(target);
        cmd.ClearRenderTarget(false, true, Color.clear);
        cmd.SetGlobalVector(DeskLightTintId, new Vector4(1f, 1f, 1f, 0f));
        cmd.SetGlobalVector(ScreenParamsId, new Vector4(target.width, target.height, 1f + 1f / target.width, 1f + 1f / target.height));
        // the eye in the frame: in front of the face (its -z), looking down its +z; a view's z runs toward the eye
        Matrix4x4 view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.Translate(new Vector3(0f, 0f, Eye)) * frame.worldToLocalMatrix;
        cmd.SetViewProjectionMatrices(view, Matrix4x4.Ortho(area.xMin, area.xMax, area.yMin, area.yMax, Near, Far));
        if (art != null && flat != null)
        {
            block.Clear();
            block.SetTexture(BaseMapId, art);
            block.SetColor(BaseColorId, tint);
            block.SetVector(BaseMapStId, new Vector4(1f, 1f, 0f, 0f));
            cmd.DrawMesh(quad, frame.localToWorldMatrix * Matrix4x4.TRS(new Vector3(area.center.x, area.center.y, 0f), Quaternion.identity, new Vector3(area.width, area.height, 1f)), flat, 0, 0, block);
        }
        Order.Clear();
        for (int i = 0; i < parts.Count; i++)
        {
            Renderer r = parts[i];
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy)
                continue;
            Material m = r.sharedMaterial;
            Order.Add((frame.InverseTransformPoint(r.bounds.center).z, m != null ? m.renderQueue : 0, r.sortingOrder, i, r));
        }
        // the deepest part first (the PaperLayers order), then by queue, then as drawn
        Order.Sort((a, b) => a.z != b.z ? b.z.CompareTo(a.z) : a.queue != b.queue ? a.queue.CompareTo(b.queue) : a.order != b.order ? a.order.CompareTo(b.order) : a.index.CompareTo(b.index));
        foreach ((float _, int _, int _, int _, Renderer r) in Order)
        {
            if (r is SpriteRenderer sprite)
            {
                Mesh mesh = SpriteMesh(sprite.sprite);
                if (mesh == null || flat == null)
                    continue;
                block.Clear();
                block.SetTexture(BaseMapId, sprite.sprite.texture);
                block.SetColor(BaseColorId, sprite.color);
                block.SetVector(BaseMapStId, new Vector4(1f, 1f, 0f, 0f));
                Matrix4x4 flip = Matrix4x4.Scale(new Vector3(sprite.flipX ? -1f : 1f, sprite.flipY ? -1f : 1f, 1f));
                cmd.DrawMesh(mesh, r.localToWorldMatrix * flip, flat, 0, 0, block);
                continue;
            }
            if (!r.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                continue;
            r.GetSharedMaterials(Materials);
            for (int s = 0; s < filter.sharedMesh.subMeshCount && s < Materials.Count; s++)
            {
                Material m = Materials[s];
                if (m == null)
                    continue;
                r.GetPropertyBlock(block);
                _lit ??= Shader.Find("Universal Render Pipeline/Lit");
                if (flat != null && m.shader == _lit)
                {
                    // a lit part (the photo's frame) bakes unlit: the solid's own cel shader lights the face once
                    if (!block.HasTexture(BaseMapId))
                        block.SetTexture(BaseMapId, m.GetTexture(BaseMapId) != null ? m.GetTexture(BaseMapId) : Texture2D.whiteTexture);
                    if (!block.HasColor(BaseColorId))
                        block.SetColor(BaseColorId, m.GetColor(BaseColorId));
                    m = flat;
                }
                cmd.DrawMesh(filter.sharedMesh, r.localToWorldMatrix, m, s, 0, block);
            }
        }
    }

    /// <summary>Puts the desk light back once a bake has run (its globals as they were before <see cref="Record"/>): the screen's own cameras read it.</summary>
    public static void Restore(CommandBuffer cmd, Vector4 deskLight) => cmd.SetGlobalVector(DeskLightTintId, deskLight);

    /// <summary>The desk light's global as it stands now (Restore puts it back).</summary>
    public static Vector4 DeskLightNow => Shader.GetGlobalVector(DeskLightTintId);

    /// <summary>A sprite's own mesh (its corners in its units, its texture points), made once.</summary>
    private static Mesh SpriteMesh(Sprite sprite)
    {
        if (sprite == null)
            return null;
        if (SpriteMeshes.TryGetValue(sprite, out Mesh mesh) && mesh != null)
            return mesh;
        Vector2[] corners = sprite.vertices;
        var vertices = new Vector3[corners.Length];
        for (int i = 0; i < corners.Length; i++)
            vertices[i] = corners[i];
        ushort[] tris = sprite.triangles;
        var triangles = new int[tris.Length];
        for (int i = 0; i < tris.Length; i++)
            triangles[i] = tris[i];
        mesh = new Mesh { name = sprite.name + "_bake", hideFlags = HideFlags.DontSave, vertices = vertices, uv = sprite.uv, triangles = triangles };
        mesh.RecalculateBounds();
        SpriteMeshes[sprite] = mesh;
        return mesh;
    }
}
