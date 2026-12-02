using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// A passport's front half on its hinge (Saleh's D3: "yes" to the passport
/// and folder opening and closing; D82, 2026-11-28: "my dude just make real 3d
/// objects": the passport is a hinged booklet of solid parts). A child of the
/// paper's sheet: a hinge on the spine, at the top of the back half's pages,
/// carrying the front half (PaperSolid.Booklet: the front board and its
/// pages, one closed solid): its inside shows the visa page from the paper's
/// face texture, its outside the cover (the holder's nation's colour with its
/// emblem in gold and the form's title under it, baked into the cover's own
/// texture), its walls the board and the page edges. Shut, it lies over the
/// data page on the back half; open, beside it over the visa page, both pages
/// at one height with the gutter between them; on no angle of its swing does
/// it pass into the back half (PaperSolidTests). It opens on the press frame
/// of a click on the shut cover (GAME_FEEL_BIBLE A1: "Click on the cover =
/// open on the press frame"; Press, from DeskDocument's pointer down), as it
/// is picked up or as it lies on the desk, and shuts again once it comes back
/// to lie on the counter (the hand-back: only as it arrives there, so a
/// booklet opened by a click on the counter stays open), on unscaled time
/// (BookletFlip: a 15 degree lift, then the swing, its overshoot a rebound off
/// the desk, never through it; at once under Reduced Motion), with
/// passport_open and passport_close (the sound bank's cues, FEEDBACK's). The
/// boards are rigid (D82). Every paper but a booklet hides it.
/// </summary>
public sealed class PaperCover : MonoBehaviour
{
    /// <summary>The hinge on the spine (it turns about its x axis: 0 shut, 180 open).</summary>
    [SerializeField] private Transform hinge;

    /// <summary>The front half's renderer (its mesh is the front half's solid, made on each Arrive).</summary>
    [SerializeField] private Renderer front;

    /// <summary>The nation's emblem on the cover (a unit quad, gold): baked into the cover's texture, never drawn to the screen.</summary>
    [SerializeField] private Renderer emblem;

    /// <summary>The emblem's gold on the cover.</summary>
    [SerializeField] private Color emblemInk = new Color(0.86f, 0.72f, 0.38f, 1f);

    /// <summary>The emblem's size as a share of the cover's width.</summary>
    [SerializeField, Range(0.1f, 0.9f)] private float emblemShare = 0.42f;

    /// <summary>The cover's title line height as a share of the cover's width (a passport's "PASSPORT" line).</summary>
    [SerializeField, Range(0.03f, 0.2f)] private float titleShare = 0.075f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

    /// <summary>How many cells a cover's sheet is cut into along each side (Sheet: DocumentCel bends a mesh at its vertices).</summary>
    public const int SheetCuts = 8;

    /// <summary>The cover sheets' shared grid (Sheet), made once.</summary>
    private static Mesh _sheet;

    /// <summary>The title line under the emblem (made on the first Arrive from the paper's text template).</summary>
    private TextMeshPro _title;

    /// <summary>The sound bank's cues for the cover's swing (SoundBank_Default; GAME_FEEL_BIBLE A1).</summary>
    private const string OpenCue = "passport_open", CloseCue = "passport_close";

    /// <summary>The front half's solid (made on each Arrive), the cover's own texture (its colour, emblem and title, baked each frame), its command buffer and its printed parts.</summary>
    private Mesh _frontMesh;
    private RenderTexture _coverTexture;
    private CommandBuffer _bake;
    private readonly List<Renderer> _coverParts = new List<Renderer>();

    /// <summary>True when the cover's print changed since its bake (an Arrive), and how many frames ago it was baked (a refresh every 30: a new title's language).</summary>
    private bool _dirty;
    private int _age;

    /// <summary>The paper's face texture the front half's inside shows (a new one, made as the paper binds, is taken at once).</summary>
    private RenderTexture _faceShown;

    /// <summary>The cover's colour and its height (metres: the visa page's), from the last Arrive.</summary>
    private Color _colour;
    private Vector2 _coverSize;

    private readonly BookletFlip _flip = new BookletFlip();
    private DeskDocument _paper;
    private DeskDraggable _drag;
    private float _spine;
    private bool _shown, _shut;

    /// <summary>True while the booklet is held or lies on the desk (last frame): coming back to the counter from there shuts it.</summary>
    private bool _out;
    private MaterialPropertyBlock _block;

    /// <summary>
    /// A booklet arrives shut: its front half (<paramref name="half"/>,
    /// PaperSolid.Booklet's Front, <paramref name="depth"/> deep) on the
    /// hinge at <paramref name="spine"/> (sheet metres, on a spread
    /// <paramref name="size"/> metres), lying over the data page, its cover in
    /// <paramref name="colour"/> with <paramref name="mark"/> (the nation's
    /// emblem; null: none) and <paramref name="title"/> (the form's title in
    /// the reading language; blank: none) printed under it from
    /// <paramref name="textTemplate"/>. <paramref name="paper"/> and its
    /// <paramref name="drag"/> say when it opens.
    /// </summary>
    public void Arrive(DeskDocument paper, DeskDraggable drag, float spine, Vector2 size, Color colour, Texture2D mark, SolidMesh half, TextMeshPro textTemplate, string title, float depth)
    {
        _paper = paper;
        _drag = drag;
        _spine = spine;
        _colour = colour;
        _shown = true;
        gameObject.SetActive(true);
        float width = size.x, visa = size.y / 2f - spine;
        _coverSize = new Vector2(width, visa);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        if (hinge != null)
        {
            hinge.localPosition = new Vector3(0f, spine, 0f);
            hinge.gameObject.SetActive(true);
            // the hinge carries the front half and its cover's print sources only (a scene built before D82 has a visa quad there)
            foreach (Transform child in hinge)
                child.gameObject.SetActive(front != null && child == front.transform || emblem != null && child == emblem.transform || _title != null && child == _title.transform);
        }
        if (front != null && front.TryGetComponent(out MeshFilter filter))
        {
            _frontMesh ??= new Mesh { name = "PassportFront" };
            DeskPaperDepth.Fill(_frontMesh, half, Vector2.one, 1f); // every corner takes the turn's bend (Show; paper-flex-2)
            filter.sharedMesh = _frontMesh;
            front.transform.localPosition = Vector3.zero;
            front.transform.localRotation = Quaternion.identity;
            front.transform.localScale = Vector3.one;
            front.sharedMaterials = new[] { front.sharedMaterial, front.sharedMaterial, front.sharedMaterial };
        }
        // the cover's print sources, laid on the shut cover (the hinge's space: y from minus the visa page's height up to the spine)
        float emblemSide = width * emblemShare;
        if (emblem != null)
        {
            emblem.gameObject.SetActive(mark != null);
            emblem.transform.localPosition = new Vector3(0f, -visa / 2f, -depth);
            emblem.transform.localRotation = Quaternion.identity;
            emblem.transform.localScale = new Vector3(emblemSide, emblemSide, 1f);
            if (mark != null)
            {
                _block ??= new MaterialPropertyBlock();
                emblem.GetPropertyBlock(_block);
                _block.SetTexture(BaseMapId, mark);
                _block.SetColor(BaseColorId, emblemInk);
                emblem.SetPropertyBlock(_block);
            }
        }
        if (textTemplate != null && hinge != null)
        {
            if (_title == null)
            {
                _title = Instantiate(textTemplate, hinge);
                _title.name = "Title";
            }
            bool titled = !string.IsNullOrEmpty(title);
            _title.gameObject.SetActive(titled);
            if (titled)
            {
                float line = width * titleShare, room = width * 0.9f;
                TmpFormText.Style(_title, FormTextRole.Title, line);
                _title.font = UiText.PaperFace(_title.font); // the culture's own font, as on the folder cover
                _title.fontStyle |= FontStyles.UpperCase;
                _title.text = title;
                _title.color = emblemInk;
                _title.alignment = TextAlignmentOptions.Center;
                _title.textWrappingMode = TextWrappingModes.NoWrap;
                // one line, shrunk to the cover's width: a long title never runs off the cover
                float wide = _title.GetPreferredValues(title).x;
                if (wide > room)
                    _title.fontSize *= room / wide;
                _title.rectTransform.sizeDelta = new Vector2(room, line * 1.5f);
                _title.rectTransform.localPosition = new Vector3(0f, -visa / 2f - emblemSide / 2f - line, -depth);
                _title.rectTransform.localRotation = Quaternion.identity;
                if (_title.TryGetComponent(out MeshRenderer titleRenderer))
                    titleRenderer.enabled = true;
                _title.ForceMeshUpdate();
            }
        }
        _flip.Shut();
        _shut = false;
        _out = false;
        _dirty = true;
        Show(true);
    }

    /// <summary>
    /// A unit quad as Unity's (facing -z, its UVs over it) cut into
    /// SheetCuts by SheetCuts cells, white in its vertex colours (DocumentCel's
    /// flex weight 1 everywhere): a cover's sheet that DocumentCel's bend
    /// (PaperBend.hlsl, vertex by vertex) curls; made once and shared (the
    /// folder's cover, FolderCover).
    /// </summary>
    public static Mesh Sheet()
    {
        if (_sheet != null)
            return _sheet;
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var colours = new List<Color>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();
        for (int j = 0; j <= SheetCuts; j++)
            for (int i = 0; i <= SheetCuts; i++)
            {
                float u = (float)i / SheetCuts, v = (float)j / SheetCuts;
                vertices.Add(new Vector3(u - 0.5f, v - 0.5f, 0f));
                uvs.Add(new Vector2(u, v));
                colours.Add(Color.white);
                normals.Add(Vector3.back);
            }
        for (int j = 0; j < SheetCuts; j++)
            for (int i = 0; i < SheetCuts; i++)
            {
                int a = j * (SheetCuts + 1) + i, b = a + SheetCuts + 1;
                triangles.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
            }
        _sheet = new Mesh { name = "CoverSheet", hideFlags = HideFlags.DontSave };
        _sheet.SetVertices(vertices);
        _sheet.SetUVs(0, uvs);
        _sheet.SetColors(colours);
        _sheet.SetNormals(normals);
        _sheet.SetTriangles(triangles, 0);
        _sheet.RecalculateBounds();
        return _sheet;
    }

    /// <summary>Puts the shared grid (Sheet) on a cover sheet's mesh filter.</summary>
    public static void UseSheet(Renderer sheet)
    {
        if (sheet != null && sheet.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != Sheet())
            filter.sharedMesh = Sheet();
    }

    /// <summary>
    /// Bows a cover's <paramref name="sheet"/> (DocumentCel's _Flex, through
    /// <paramref name="block"/>, its other properties kept): its hinge end flat
    /// and its free edge, toward <paramref name="freeEdge"/> in the sheet's own
    /// plane, curled twice <paramref name="bow"/> (metres, along the sheet's
    /// own +z: positive away from its front); none at 0.
    /// </summary>
    public static void Bow(Renderer sheet, MaterialPropertyBlock block, Vector2 freeEdge, float bow)
    {
        if (sheet == null)
            return;
        Vector3 size = sheet.transform.localScale;
        PaperBend bend = CoverBow.Of(freeEdge.x, freeEdge.y, bow);
        sheet.GetPropertyBlock(block);
        block.SetVector(FlexId, new Vector4(bend.DirX, bend.DirY, bend.Bow, bend.Lag));
        block.SetVector(Flex2Id, Vector4.zero);
        block.SetVector(FlexSizeId, new Vector4(Mathf.Abs(size.x), Mathf.Abs(size.y), 0f, 0f));
        sheet.SetPropertyBlock(block);
    }

    private static readonly int FlexId = Shader.PropertyToID("_Flex"), Flex2Id = Shader.PropertyToID("_Flex2"), FlexSizeId = Shader.PropertyToID("_FlexSize");

    /// <summary>
    /// Lays a flat mark printed on a cover's sheet (<paramref name="mark"/>:
    /// the folder's seal; at <paramref name="rest"/> on the flat sheet, both in
    /// the hinge's space, <paramref name="half"/> metres each way) on the bow
    /// Bow gives the sheet (its free edge toward <paramref name="freeEdge"/>,
    /// curled twice <paramref name="bow"/>): CoverBow.Ride (pure, tested) says
    /// how far to move it along z and how to turn it, so the bowing board
    /// never comes up through the mark; flat, the mark lies at rest.
    /// </summary>
    public static void Ride(Transform mark, Vector3 rest, Vector2 half, Transform sheet, Vector2 freeEdge, float bow)
    {
        if (mark == null || sheet == null)
            return;
        Vector3 place = sheet.localPosition, size = sheet.localScale;
        (float depth, float pitch, float yaw) = CoverBow.Ride(rest.x, rest.y, half.x, half.y, place.x, place.y, size.x, size.y, CoverBow.Of(freeEdge.x, freeEdge.y, bow));
        mark.localPosition = rest + new Vector3(0f, 0f, depth);
        mark.localRotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    /// <summary>The front half while the booklet shows shut or swings (what is drawn over its data page), else null (open, or no booklet).</summary>
    public Renderer ShutFace => _shown && _flip.State != CoverState.Open ? front : null;

    /// <summary>The front half while the booklet lies open (its inside page, laid out above the data page), else null: the guide's rim goes round it too (documents-24).</summary>
    public Renderer OpenFace => _shown && _flip.State == CoverState.Open ? front : null;

    /// <summary>True while the booklet shows shut or swings (its front half stands over its face).</summary>
    public bool IsShut => _shown && _flip.State != CoverState.Open;

    /// <summary>A press on the booklet (DeskDocument's pointer down, the left button): a shut cover swings open on the press frame (GAME_FEEL_BIBLE A1); a drag from it works open or closed.</summary>
    public void Press()
    {
        if (!_shown || _paper == null)
            return;
        Swing(_flip.Open(UiMotion.Amount.Still), OpenCue);
        Show(false);
    }

    /// <summary>True while the front half is drawn (ShowFront).</summary>
    public bool FrontShown => front != null && front.enabled;

    /// <summary>Draws the front half or cuts it away: an open passport's data page lifted alone shows no sliver of the visa page in its margin (DeskDocument.ShowAlone).</summary>
    public void ShowFront(bool shown)
    {
        if (front != null)
            front.enabled = shown;
    }

    private static readonly int ClipId = Shader.PropertyToID("_Clip");
    private MaterialPropertyBlock _clipBlock;

    /// <summary>lift-fit: cuts the open front half away from its free edge in toward the spine by <paramref name="share"/> (0 none, 1 all), so the visa page leaves a lifted data page's margin over the lift, not in one frame (DeskDocument.ShowAlone).</summary>
    public void CutFront(float share)
    {
        if (front == null)
            return;
        // DocumentCel cuts where a x + b y > c: here where y < line (the hinge's space: the free edge at minus the visa page's height, the spine at 0)
        float line = share > 0f ? -_coverSize.y * (1f - share) : -10f;
        _clipBlock ??= new MaterialPropertyBlock();
        for (int i = 0; i < front.sharedMaterials.Length; i++)
        {
            front.GetPropertyBlock(_clipBlock, i);
            _clipBlock.SetVector(ClipId, new Vector4(0f, -1f, -line, 0f));
            front.SetPropertyBlock(_clipBlock, i);
        }
    }

    /// <summary>No cover (a paper that is no booklet).</summary>
    public void Hide()
    {
        _shown = false;
        _paper = null;
        gameObject.SetActive(false);
    }

    /// <summary>Opens on a pick-up or lying on the desk; shuts as it comes back to lie on the counter (from a hold or the desk); the swing on unscaled time.</summary>
    private void Update()
    {
        if (!_shown || _paper == null)
            return;
        bool held = _drag != null && _drag.IsDragging;
        bool still = UiMotion.Amount.Still;
        bool outThere = held || _paper.Zone == DeskZone.Desk;
        if (outThere)
            Swing(_flip.Open(still), OpenCue);
        else if (_out && _paper.Zone == DeskZone.Counter)
            Swing(_flip.Close(still), CloseCue);
        _out = outThere;
        _flip.Tick(Time.unscaledDeltaTime);
        Show(false);
    }

    /// <summary>
    /// Each frame: the cover's own texture baked (its colour, the emblem and
    /// the title; FaceBake) and the front half's three faces shown: its
    /// inside the paper's face texture (the visa page), its walls plain, its
    /// outside the cover.
    /// </summary>
    private void LateUpdate()
    {
        if (!_shown || _paper == null || hinge == null || front == null || emblem == null)
            return;
        FaceBake.Parts(hinge, _coverParts, front.transform, null);
        RenderTexture was = _coverTexture;
        _coverTexture = FaceBake.Texture(_coverTexture, _coverSize, 512, "PassportCover");
        if (!_dirty && _coverTexture == was && _paper.FaceTexture == _faceShown && ++_age < 30)
            return;
        _faceShown = _paper.FaceTexture;
        _dirty = false;
        _age = 0;
        _bake ??= new CommandBuffer { name = "PassportCover" };
        _block ??= new MaterialPropertyBlock();
        Vector4 light = FaceBake.DeskLightNow;
        FaceBake.Record(_bake, _coverTexture, hinge, new Rect(-_coverSize.x / 2f, -_coverSize.y, _coverSize.x, _coverSize.y),
                        Texture2D.whiteTexture, _colour, FaceBake.Flat(emblem.sharedMaterial), _coverParts, _block);
        FaceBake.Restore(_bake, light);
        Graphics.ExecuteCommandBuffer(_bake);
        // each face's own block read first: it keeps the turn's bend (Show)
        for (int i = 0; i < 3; i++)
        {
            front.GetPropertyBlock(_block, i);
            _block.SetColor(BaseColorId, Color.white);
            Texture art = i == 0 ? _paper.FaceTexture : i == 1 ? Texture2D.whiteTexture : _coverTexture;
            if (art != null)
                _block.SetTexture(BaseMapId, art);
            front.SetPropertyBlock(_block, i);
        }
    }

    /// <summary>The swing's cue when one started.</summary>
    private static void Swing(bool started, string cue)
    {
        if (started)
            Sounds.Play(cue);
    }

    /// <summary>The hinge at the cover's angle; the booklet's boxes shut (its visa page takes no pointer) unless it lies open.</summary>
    private void Show(bool force)
    {
        if (hinge != null)
            hinge.localRotation = Quaternion.Euler(_flip.Angle, 0f, 0f);
        ShowBend(_paper.PageTurnBow * _flip.Flex);
        bool shut = _flip.State != CoverState.Open;
        if (shut == _shut && !force)
            return;
        _shut = shut;
        _paper.ShowShut(shut, _spine);
    }

    /// <summary>How far the front half's free edge bends from flat now (metres, along its own z: positive behind an opening swing): its pages trail the turn (paper-flex-2); 0 shut or open at rest.</summary>
    public float PageBend { get; private set; }

    /// <summary>
    /// Bends the front half (its pages and board as one, so it keeps its
    /// thickness) so its free edge lies <paramref name="bend"/> metres off
    /// flat and its hinge end stays flat (DocumentCel's _Flex in each of its
    /// three faces' blocks: a depth of bow times (2 y) squared, y metres from
    /// the hinge, so the bow is the bend over four times the visa page's height squared).
    /// </summary>
    private void ShowBend(float bend)
    {
        if (front == null || bend == PageBend)
            return;
        PageBend = bend;
        float visa = Mathf.Max(_coverSize.y, 1e-4f);
        _flexBlock ??= new MaterialPropertyBlock();
        for (int i = 0; i < 3; i++)
        {
            front.GetPropertyBlock(_flexBlock, i);
            _flexBlock.SetVector(FlexId, new Vector4(0f, 1f, bend / (4f * visa * visa), 0f));
            _flexBlock.SetVector(Flex2Id, Vector4.zero);
            _flexBlock.SetVector(FlexSizeId, new Vector4(_coverSize.x, visa, 0f, 0f));
            front.SetPropertyBlock(_flexBlock, i);
        }
    }

    private MaterialPropertyBlock _flexBlock;

    private void OnDestroy()
    {
        if (_frontMesh != null)
            Destroy(_frontMesh);
        if (_coverTexture != null)
        {
            _coverTexture.Release();
            Destroy(_coverTexture);
        }
        _bake?.Release();
    }
}
