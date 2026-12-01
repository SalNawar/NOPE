using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The modelled body of one thing lying on the desk (Saleh 2026-10-17: "use
/// canva and blender to make actual 3d documents"): a paper, the rulebook
/// folder, a folder's tab. A paper is one closed solid (D82, Saleh
/// 2026-11-28: "my dude just make real 3d objects"; PaperSolid): its face's
/// mesh is the whole slab, its print baked onto its top face
/// (DeskDocument.Face), its walls and bottom plain, rigid; a passport's face
/// is its back half (PaperCover carries the front half on its hinge). The
/// folder and its tabs wear Blender's models (Assets/Art/Office/Gameplay/
/// Documents, a Top and a Body in the edge atlas) from Build Office UI. All
/// are drawn in the cel shader TimeDesk/DocumentCel (no hour's light
/// crosses the text; the desk light's level and tint, DeskLight.hlsl, do).
/// Under it lies a soft contact shadow in the cel kit's ink
/// (PaperDepth.Shadow): tight at rest, and while its drag holds it up wider,
/// softer and further to the bottom right, easing back when it is dropped
/// (DeskConfigSO's shadow knobs); hovered, it lifts part of the way (D15:
/// papers lift, HoverLift); darker the higher it lies in the papers' stack
/// (BUG-40c: DeskEvents.StackChanged, PaperDepth.RankStrength). A page turn
/// flicks its loose sheets (Flick: D3 retires "the folder never bends"), and
/// every bend it shows is reported (Bent) so the folder's printed rows ride it
/// (DeskRulebook). The folder's shut cover hides the board it folded off
/// (ClipLeftOf). Nothing here takes a click: the click boxes are the face's
/// own.
/// </summary>
public sealed class DeskPaperDepth : MonoBehaviour
{
    /// <summary>The face's mesh filter: a paper's solid (Wear), the folder's Top.</summary>
    [SerializeField] private MeshFilter face;

    /// <summary>The body's mesh filter (the folder model's sides, in the edge atlas; a paper's solid needs none).</summary>
    [SerializeField] private MeshFilter body;

    /// <summary>The contact shadow (Paper_Shadow: blended over whatever lies under it).</summary>
    [SerializeField] private MeshFilter shadow;

    /// <summary>The thing's drag (optional): while it holds the thing up the shadow lifts with it.</summary>
    [SerializeField] private DeskDraggable drag;

    private static readonly int FlexId = Shader.PropertyToID("_Flex"), Flex2Id = Shader.PropertyToID("_Flex2"), FlexSizeId = Shader.PropertyToID("_FlexSize");
    private static readonly int ClipId = Shader.PropertyToID("_Clip");

    /// <summary>Raised with every bend the model shows (SetBend, a flick's every step; PaperBend.Flat when it lies flat again): the folder's printed rows ride it (DeskRulebook).</summary>
    public event Action<PaperBend> Bent;

    /// <summary>The face's size the bend shown is laid over (metres).</summary>
    public Vector2 BendSize => _bendSize;

    /// <summary>The model's renderers (its face's, its body's and its shadow's), found once.</summary>
    private Renderer[] _flexed;
    private MaterialPropertyBlock _flexBlock;
    private PaperBend _bendShown = PaperBend.Flat;

    /// <summary>How far the contact shadow reaches beside the thing at most (metres: its held spread and lean): it sinks under a bend by the slope over this (PaperDepth.shader).</summary>
    private float ShadowReach => _config != null ? Mathf.Max(_config.shadowHeldSpread + _config.shadowHeldOffset, _config.shadowSpread + _config.shadowOffset) : 0.05f;
    private Vector2 _bendSize;

    /// <summary>How far under the bottom of the thing the shadow lies (metres): clear of it for the depth buffer.</summary>
    private const float ShadowGap = 0.00005f;

    /// <summary>How long a hover lift eases up or down (seconds; GAME_FEEL_BIBLE's Balanced spring, about 90 ms).</summary>
    private const float HoverSeconds = 0.09f;

    private DeskConfigSO _config;
    private List<(float x, float y)> _outline = new List<(float x, float y)>();
    private Vector2 _size = Vector2.one;
    private float _thickness;
    private float _strength = 1f;
    private bool _built;
    private Mesh _shadowMesh;

    /// <summary>The shadow's mesh as PaperDepth.Shadow builds it, then its corners and colours as Unity takes them: all three kept and rebuilt in place, so a hold's or a hover's ease, which rebuilds the shadow every frame, allocates nothing here (BUG-65g; DocLookTests.Shadow_ARebuildIntoTheSameMesh_AllocatesNothing_AndMatchesAFreshOne).</summary>
    private readonly DepthMesh _shadowDepth = new DepthMesh();
    private readonly List<Vector3> _shadowVertices = new List<Vector3>();
    private readonly List<Color> _shadowColours = new List<Color>();

    /// <summary>How far the thing is held up now, 0 lying to 1 held (eases between them).</summary>
    private float _held;

    /// <summary>The share of a hold the hover lifts it by (0: not hovered; HoverLift).</summary>
    private float _hover;

    /// <summary>True from a hold until its drop has eased down (the drop keeps the config's pace).</summary>
    private bool _fromHold;

    /// <summary>Its contact shadow's darkness for its place in the papers' stack (PaperDepth.RankStrength).</summary>
    private float _rank = 1f;

    /// <summary>The paper this body belongs to (its rank comes with it), found once; null for the folder and its tabs.</summary>
    private DeskDocument _paper;

    /// <summary>A page turn's flick: its bend at its start, how long it lasts and how far through it is (seconds).</summary>
    private PaperBend _flick = PaperBend.Flat;
    private float _flickSeconds, _flickElapsed;

    private void Awake() => _paper = GetComponentInParent<DeskDocument>(true);

    private void OnEnable() => DeskEvents.StackChanged += HandleStackChanged;

    private void OnDisable() => DeskEvents.StackChanged -= HandleStackChanged;

    /// <summary>A paper's place in the stack changed: its shadow darkens with its rank (BUG-40c).</summary>
    private void HandleStackChanged(DeskDocument paper, int rank)
    {
        if (paper == null || paper != _paper)
            return;
        float strength = PaperDepth.RankStrength(rank);
        if (Mathf.Approximately(strength, _rank))
            return;
        _rank = strength;
        ShowShadow();
    }

    /// <summary>The paper's solid as worn (its face's mesh; destroyed with it).</summary>
    private Mesh _solid;

    /// <summary>The face mesh's corners in its unit space and how much each takes the bend (z: DocumentCel's vertex alpha); from Wear, or read once from the folder's model.</summary>
    private readonly List<Vector3> _worn = new List<Vector3>();

    /// <summary>
    /// How far the face mesh's corners lie from flat now, from the nearest
    /// to the farthest (metres, in the thing's own frame): the bend shown,
    /// as DocumentCel draws it on the mesh (each corner by its vertex alpha);
    /// 0 for a rigid solid.
    /// </summary>
    public float Deflection()
    {
        if (_bendShown.IsFlat)
            return 0f;
        if (_worn.Count == 0 && _solid == null)
        {
            // the folder's model (its loose sheets take the flick): its corners by their vertex alpha, for the rig's measure;
            // an unreadable model is unmeasured (0), never a guess that counts its boards
            Mesh model = face != null ? face.sharedMesh : null;
            if (model != null && model.isReadable)
            {
                Vector3[] corners = model.vertices;
                Color[] colours = model.colors;
                for (int i = 0; i < corners.Length; i++)
                    _worn.Add(new Vector3(corners[i].x, corners[i].y, colours.Length == corners.Length ? colours[i].a : 0f));
            }
        }
        float least = float.MaxValue, most = float.MinValue;
        foreach (Vector3 p in _worn)
        {
            if (p.z <= 0f)
                continue; // a board or a rigid corner takes no bend: not in the measure
            float d = _bendShown.Depth(p.x * 2f, p.y * 2f, _bendSize.x, _bendSize.y) * p.z;
            least = Mathf.Min(least, d);
            most = Mathf.Max(most, d);
        }
        return most >= least ? most - least : 0f;
    }

    /// <summary>
    /// A paper wears <paramref name="solid"/> (PaperSolid, metres) as its
    /// face's mesh, in the face's unit space (the face is scaled to
    /// <paramref name="size"/>), its three groups as three submeshes in the
    /// face's one cel material (the print, the walls, the bottom); no
    /// separate body. A <paramref name="flexible"/> solid (a sheet, not a
    /// card or the passport: documents-20) takes the bend in DocumentCel,
    /// every corner of it alike, so its print, walls and bottom bend as one
    /// and it keeps its thickness.
    /// </summary>
    public void Wear(SolidMesh solid, Vector2 size, bool flexible = false)
    {
        if (face == null || solid == null)
            return;
        _solid ??= new Mesh { name = "PaperSolid" };
        Fill(_solid, solid, size, flexible ? 1f : 0f);
        _worn.Clear();
        float px = Mathf.Max(size.x, 1e-6f), py = Mathf.Max(size.y, 1e-6f);
        foreach ((float x, float y, float z) v in solid.Vertices)
            _worn.Add(new Vector3(v.x / px, v.y / py, flexible ? 1f : 0f));
        face.sharedMesh = _solid;
        if (body != null)
            body.sharedMesh = null;
        if (face.TryGetComponent(out Renderer faceRenderer))
            faceRenderer.sharedMaterials = new[] { faceRenderer.sharedMaterial, faceRenderer.sharedMaterial, faceRenderer.sharedMaterial };
    }

    /// <summary>
    /// Puts <paramref name="solid"/> (metres) into <paramref name="mesh"/>,
    /// each corner divided by <paramref name="per"/> (the unit space of a face
    /// scaled to it; (1, 1): metres), its walls' normals kept true once
    /// scaled, every corner bent by <paramref name="flex"/> of the bend
    /// (vertex alpha: 0 rigid, DocumentCel never bends it; 1 a sheet), its
    /// Top, Sides and Under groups as submeshes 0, 1 and 2.
    /// </summary>
    public static void Fill(Mesh mesh, SolidMesh solid, Vector2 per, float flex = 0f)
    {
        float px = Mathf.Max(per.x, 1e-6f), py = Mathf.Max(per.y, 1e-6f);
        var vertices = new List<Vector3>(solid.Vertices.Count);
        var normals = new List<Vector3>(solid.Vertices.Count);
        var uvs = new List<Vector2>(solid.Vertices.Count);
        var colours = new List<Color>(solid.Vertices.Count);
        for (int i = 0; i < solid.Vertices.Count; i++)
        {
            (float x, float y, float z) v = solid.Vertices[i], n = solid.Normals[i];
            vertices.Add(new Vector3(v.x / px, v.y / py, v.z));
            normals.Add(new Vector3(n.x * px, n.y * py, n.z).normalized);
            uvs.Add(new Vector2(solid.Uvs[i].u, solid.Uvs[i].v));
            Rgba c = solid.Colours[i];
            colours.Add(new Color(c.R, c.G, c.B, flex));
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colours);
        mesh.subMeshCount = 3;
        mesh.SetTriangles(solid.Top, 0);
        mesh.SetTriangles(solid.Sides, 1);
        mesh.SetTriangles(solid.Under, 2);
        mesh.RecalculateBounds();
    }

    /// <summary>
    /// Bends the model while it moves (PaperPhysics, PaperBend; Saleh's 1018a
    /// playtest: "all documents are stiff"): its flexible parts (loose sheets,
    /// pages; DocumentCel's vertex alpha) take <paramref name="bend"/> (its
    /// bow along its travel, its twist and its ripple) over a face of
    /// <paramref name="size"/> metres. Flat again with PaperBend.Flat.
    /// </summary>
    public void SetBend(PaperBend bend, Vector2 size)
    {
        if (bend.Equals(_bendShown) && size == _bendSize)
            return;
        _bendShown = bend;
        _bendSize = size;
        _flexBlock ??= new MaterialPropertyBlock();
        foreach (Renderer r in Flexed())
        {
            WriteBend(r, -1, bend, size);
            // a worn solid's three submeshes carry their own blocks (DeskDocument.Face's print), which hide the renderer's: the bend goes in each (paper-flex-2)
            if (_solid != null && face != null && r.gameObject == face.gameObject)
                for (int i = 0; i < 3; i++)
                    WriteBend(r, i, bend, size);
        }
        Bent?.Invoke(bend);
    }

    /// <summary>Puts <paramref name="bend"/> over <paramref name="size"/> into <paramref name="r"/>'s own block (<paramref name="index"/> -1) or its material <paramref name="index"/>'s, its other properties kept.</summary>
    private void WriteBend(Renderer r, int index, PaperBend bend, Vector2 size)
    {
        if (index < 0)
            r.GetPropertyBlock(_flexBlock);
        else
            r.GetPropertyBlock(_flexBlock, index);
        _flexBlock.SetVector(FlexId, new Vector4(bend.DirX, bend.DirY, bend.Bow, bend.Lag));
        _flexBlock.SetVector(Flex2Id, new Vector4(bend.Twist, bend.Flutter, bend.Phase, bend.Waves));
        _flexBlock.SetVector(FlexSizeId, new Vector4(size.x, size.y, ShadowReach, bend.Curl));
        if (index < 0)
            r.SetPropertyBlock(_flexBlock);
        else
            r.SetPropertyBlock(_flexBlock, index);
    }

    /// <summary>
    /// A page turn (D3: the folder bends now; GAME_FEEL_BIBLE A3, a bow of at
    /// most 3 mm on the flip): the loose sheets take <paramref name="bend"/>
    /// at once and ease flat over <paramref name="seconds"/> (none under
    /// Reduced Motion), over a face of <paramref name="size"/> metres.
    /// </summary>
    public void Flick(PaperBend bend, Vector2 size, float seconds)
    {
        if (UiMotion.Amount.Still || seconds <= 0f)
            return;
        _flick = bend;
        _flickSeconds = seconds;
        _flickElapsed = 0f;
        SetBend(bend, size);
    }

    /// <summary>Hides the face and the body left of <paramref name="x"/> (the face's unit space, across): the folder's left board while it is shut over the right sheet (FolderCover); a value past the face's left edge shows it whole.</summary>
    public void ClipLeftOf(float x) => Clip(new Vector4(-1f, 0f, -x, 0f));

    /// <summary>Hides the face and the body below <paramref name="y"/> (the face's unit space, up): an open passport's data page while its visa page is lifted alone (DeskDocument.ShowAlone); a value under the face's foot shows it whole.</summary>
    public void ClipBelow(float y) => Clip(new Vector4(0f, -1f, -y, 0f));

    /// <summary>DocumentCel's _Clip on the face and the body (never the shadow): cut where a x + b y > c.</summary>
    private void Clip(Vector4 line)
    {
        _flexBlock ??= new MaterialPropertyBlock();
        foreach (Renderer r in Flexed())
        {
            if (shadow != null && r.gameObject == shadow.gameObject)
                continue;
            r.GetPropertyBlock(_flexBlock);
            _flexBlock.SetVector(ClipId, line);
            r.SetPropertyBlock(_flexBlock);
        }
    }

    /// <summary>The hover lift (D15: a paper under the pointer lifts, Papers, Please-style, and no outline is drawn on it): <paramref name="share"/> of a hold's shadow lift (0 lying; InteractionFeedbackSO.paperHoverLift), eased like a hold.</summary>
    public void HoverLift(float share) => _hover = Mathf.Clamp01(share);

    /// <summary>The face's, the body's and the shadow's renderers (found once).</summary>
    private Renderer[] Flexed()
    {
        if (_flexed != null)
            return _flexed;
        var found = new List<Renderer>();
        if (face != null && face.TryGetComponent(out Renderer faceRenderer))
            found.Add(faceRenderer);
        if (body != null && body.TryGetComponent(out Renderer bodyRenderer))
            found.Add(bodyRenderer);
        if (shadow != null && shadow.TryGetComponent(out Renderer shadowRenderer))
            found.Add(shadowRenderer); // its contact shadow bends with it: the drooping face never dips through it
        _flexed = found.ToArray();
        return _flexed;
    }

    /// <summary>
    /// Lays the thing's contact shadow under <paramref name="outline"/> (the
    /// face's unit space; <paramref name="size"/> its metres), at the foot of
    /// its <paramref name="thickness"/>, from <paramref name="config"/>'s
    /// shadow knobs (<paramref name="strength"/> scales its darkness).
    /// </summary>
    public void Build(List<(float x, float y)> outline, float thickness, Vector2 size, DeskConfigSO config, float strength = 1f)
    {
        _config = config;
        _outline = outline ?? new List<(float x, float y)>();
        _size = size;
        _thickness = thickness;
        _strength = strength;
        _built = true;
        _held = drag != null && drag.IsDragging ? 1f : 0f;
        ShowShadow();
    }

    /// <summary>Only while something changes: eases the shadow toward held, hovered or lying (at once under Reduced Motion), and runs a page turn's flick flat.</summary>
    private void Update()
    {
        if (_flickSeconds > 0f)
        {
            _flickElapsed += Time.unscaledDeltaTime;
            float left = 1f - Mathf.Clamp01(_flickElapsed / _flickSeconds);
            PaperBend fading = left <= 0f ? PaperBend.Flat
                : new PaperBend(_flick.DirX, _flick.DirY, _flick.Bow * left * left, _flick.Lag, _flick.Twist * left * left, 0f, 0f, 0f);
            SetBend(fading, _bendSize);
            if (left <= 0f)
                _flickSeconds = 0f;
        }
        if (!_built || _config == null)
            return;
        bool held = drag != null && drag.IsDragging;
        float target = held ? 1f : _hover;
        if (Mathf.Approximately(_held, target))
            return;
        if (held)
            _fromHold = true;
        // a hold and its drop ease at the config's pace; a hover's lift at the Balanced spring's
        float seconds = UiMotion.Amount.Still ? 0f : _fromHold ? (target > _held ? _config.shadowLiftSeconds : _config.shadowDropSeconds) : HoverSeconds;
        _held = seconds > 0f ? Mathf.MoveTowards(_held, target, Time.unscaledDeltaTime / seconds) : target;
        if (!held && _held <= target + 1e-4f)
            _fromHold = false;
        ShowShadow();
    }

    /// <summary>The shadow at the hold now: between the config's lying and held spread, offset and darkness, darker by its rank in the stack.</summary>
    private void ShowShadow()
    {
        if (shadow == null || _config == null)
            return;
        float eased = _held * _held * (3f - 2f * _held);
        float spread = Mathf.Lerp(_config.shadowSpread, _config.shadowHeldSpread, eased);
        float offset = Mathf.Lerp(_config.shadowOffset, _config.shadowHeldOffset, eased);
        float alpha = Mathf.Clamp01(Mathf.Lerp(_config.shadowAlpha, _config.shadowHeldAlpha, eased) * _strength * _rank);
        DepthMesh mesh = PaperDepth.Shadow(_outline, _size.x, _size.y, _thickness + ShadowGap, spread,
                                           offset * PaperDepth.LeanRight, -offset * PaperDepth.LeanNear, alpha, _shadowDepth);
        _shadowVertices.Clear();
        foreach ((float x, float y, float z) v in mesh.Vertices)
            _shadowVertices.Add(new Vector3(v.x, v.y, v.z));
        _shadowColours.Clear();
        foreach (Rgba c in mesh.Colours)
            _shadowColours.Add(new Color(c.R, c.G, c.B, c.A));
        _shadowMesh ??= new Mesh { name = "PaperShadow" };
        _shadowMesh.Clear();
        _shadowMesh.SetVertices(_shadowVertices);
        _shadowMesh.SetColors(_shadowColours);
        _shadowMesh.SetTriangles(mesh.Triangles, 0);
        _shadowMesh.RecalculateBounds();
        shadow.sharedMesh = _shadowMesh;
    }

    private void OnDestroy()
    {
        if (_shadowMesh != null)
            Destroy(_shadowMesh);
        if (_solid != null)
            Destroy(_solid);
    }
}
