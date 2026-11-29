using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The paper as one solid thing (D82, Saleh 2026-11-28: "my dude just make
/// real 3d objects"; DeskDocument's face half): its solid (PaperSolid: a
/// sheet 2 mm, a card 3 mm, a passport's two 6 mm halves (12 mm shut);
/// DeskConfigSO's thickness knobs), worn by its face (DeskPaperDepth.Wear),
/// and its print baked onto the solid's top face (FaceBake): the face art, the
/// texts, the fills and lines, the seal and marks, the photo, the stamps, the
/// box tints and the UV and microprint marks all land in the face texture and
/// move with the solid as one. No printed part is drawn to the screen. The
/// bake runs when the print changes (RepaintFace: a print, a stamp, a tint,
/// the photo, a text's new mesh, a UV or microprint mark) and every
/// FaceRefreshFrames frames besides; moving the paper needs none (the print
/// is baked in the sheet's own space).
/// </summary>
public sealed partial class DeskDocument
{
    /// <summary>The paper's face texture (its print, baked when it changes and every 30 frames), its command buffer and the parts it draws.</summary>
    private RenderTexture _faceTexture;
    private CommandBuffer _bake;
    private readonly List<Renderer> _printParts = new List<Renderer>();
    private MaterialPropertyBlock _bakeBlock;

    /// <summary>True when the print changed since its last bake, and how many frames ago it was baked.</summary>
    private bool _faceDirty = true;
    private int _faceAge;

    /// <summary>The most frames between two bakes of an unchanged print (a change missed by RepaintFace shows within half a second).</summary>
    private const int FaceRefreshFrames = 30;

    /// <summary>The paper's print changed (a mark, a tint, a text): it is baked again at the end of this frame.</summary>
    public void RepaintFace() => _faceDirty = true;

    /// <summary>Every text that makes a new mesh (TextMeshPro's event) repaints the paper it prints on.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void HearTexts()
    {
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(TextChanged);
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(TextChanged);
    }

    private static void TextChanged(Object text)
    {
        if (text is Component part && part != null && part.GetComponentInParent<DeskDocument>(true) is DeskDocument paper)
            paper.RepaintFace();
    }

    /// <summary>The face art's tint (the look's paper colour; white over art).</summary>
    private Color _faceTint = Color.white;

    /// <summary>The paper's print as its solid shows it (the passport's front half shows its visa page from it).</summary>
    public RenderTexture FaceTexture => _faceTexture;

    /// <summary>True when the printed <paramref name="part"/> shows on the paper's face (baked there, D82): every part but one on a shut passport's visa page (its front half lies over it).</summary>
    public bool PrintShows(Component part) =>
        part != null && !(_kind == PaperKind.Booklet && cover != null && cover.IsShut && sheet != null && OverSpine(part.transform, SpineY()));

    /// <summary>True while the paper's solid was drawn on a screen last frame (its print shows through it: PrintShows).</summary>
    public bool FaceDrawn => paperQuad != null && paperQuad.isVisible;

    /// <summary>What stands over the paper's face (metres): a shut passport's front half, nothing else (the stack lays what lies on it over it: PaperLayers.Lifts).</summary>
    public float Rise => _kind == PaperKind.Booklet && cover != null && cover.IsShut ? Thickness : 0f;

    /// <summary>
    /// The paper's solid for <paramref name="kind"/> round
    /// <paramref name="outline"/> (the face's unit space): a sheet or a card
    /// one slab its Thickness deep, its edges <paramref name="edge"/>; a
    /// passport its back half (the front half rides its cover's hinge:
    /// ShowCover).
    /// </summary>
    private void WearSolid(PaperKind kind, List<(float x, float y)> outline, Color edge)
    {
        if (depth == null)
            return;
        var rim = new Rgba(edge.r, edge.g, edge.b, 0f);
        SolidMesh solid;
        if (kind == PaperKind.Booklet)
            solid = BookletParts().back;
        else
        {
            var metres = outline.ConvertAll(p => (p.x * Size.x, p.y * Size.y));
            // a sheet bends (documents-20): its faces get corners inside them to curve (8 rings, edges of at most 15 mm)
            bool sheet = kind == PaperKind.Sheet;
            solid = PaperSolid.Slab(metres, Thickness, Spread, (x, y) => new Rgba(1f, 1f, 1f, 0f), Spread, rim, null, (x, y, z) => rim,
                                    sheet ? 8 : 1, sheet ? 0.015f : 0f);
        }
        depth.Wear(solid, Size, kind == PaperKind.Sheet);
    }

    /// <summary>A point of the face (sheet metres) as a point of its face texture.</summary>
    private (float u, float v) Spread(float x, float y) => (x / Mathf.Max(Size.x, 1e-6f) + 0.5f, y / Mathf.Max(Size.y, 1e-6f) + 0.5f);

    /// <summary>The passport's two halves (PaperSolid.Booklet): its spread, its spine, each half its Thickness deep, its boards in its cover's colour.</summary>
    private (SolidMesh back, SolidMesh front) BookletParts()
    {
        Color board = CoverInk();
        return PaperSolid.Booklet(Size.x, Size.y, SpineY(), Thickness, _config != null ? _config.bookletCorner : 0.003f,
                                  new Rgba(board.r, board.g, board.b, 0f), new Rgba(0.97f, 0.95f, 0.88f, 0f),
                                  new Rgba(0.8f, 0.76f, 0.68f, 0f), new Rgba(0.84f, 0.82f, 0.8f, 0f), 8, 0.015f); // its front half bends as it turns (paper-flex-2): rings as a sheet's
    }

    /// <summary>The booklet's spine on the sheet (metres up the page from its centre; the form's Spine item, 0 without one).</summary>
    private float SpineY()
    {
        if (_form != null)
            foreach (FormItem item in _form.Items)
                if (item.Kind == FormItemKind.Spine)
                    return Local(item.Rect).center.y;
        return 0f;
    }

    /// <summary>The passport's cover colour (the form's Cover item: the holder's nation), a dark blue without one.</summary>
    private Color CoverInk()
    {
        string colour = null;
        if (_form != null)
            foreach (FormItem item in _form.Items)
                if (item.Kind == FormItemKind.Cover && !string.IsNullOrEmpty(item.Text))
                    colour = item.Text;
        return EmblemArt.Ink(colour, new Color(0.14f, 0.19f, 0.37f, 1f));
    }

    /// <summary>Each frame, after every part has moved: a new printed part kept off the screen, and the paper's print baked onto its solid's top face when it changed.</summary>
    private void LateUpdate()
    {
        if (_form == null || sheet == null || paperQuad == null || _config == null || seal == null)
            return;
        FaceBake.Parts(sheet, _printParts, paperQuad.transform, cover != null ? cover.transform : null);
        RenderTexture was = _faceTexture;
        _faceTexture = FaceBake.Texture(_faceTexture, Size, _config.faceTexels, "PaperFace");
        if (!_faceDirty && _faceTexture == was && ++_faceAge < FaceRefreshFrames)
            return;
        _faceDirty = false;
        _faceAge = 0;
        _bake ??= new CommandBuffer { name = "PaperFace" };
        _bakeBlock ??= new MaterialPropertyBlock();
        Texture art = _faceArt != null ? _faceArt : paperQuad.sharedMaterial != null ? paperQuad.sharedMaterial.GetTexture(BaseMapId) : null;
        Vector4 light = FaceBake.DeskLightNow;
        FaceBake.Record(_bake, _faceTexture, sheet, new Rect(-Size.x / 2f, -Size.y / 2f, Size.x, Size.y),
                        art != null ? art : Texture2D.whiteTexture, _faceTint, FaceBake.Flat(seal.sharedMaterial), _printParts, _bakeBlock);
        FaceBake.Restore(_bake, light);
        Graphics.ExecuteCommandBuffer(_bake);
        // the solid's top face shows the print; its walls and bottom their own colours
        // each submesh's own block read first: it keeps the bend DeskPaperDepth.SetBend put in it (a per-material block hides the renderer's; paper-flex-2)
        _block ??= new MaterialPropertyBlock();
        for (int i = 0; i < 3; i++)
        {
            paperQuad.GetPropertyBlock(_block, i);
            _block.SetTexture(BaseMapId, i == 0 ? (Texture)_faceTexture : Texture2D.whiteTexture);
            _block.SetColor(BaseColorId, Color.white);
            paperQuad.SetPropertyBlock(_block, i);
        }
    }

    /// <summary>The face texture and its command buffer go with the paper.</summary>
    private void ReleaseFace()
    {
        if (_faceTexture != null)
        {
            _faceTexture.Release();
            Destroy(_faceTexture);
        }
        _bake?.Release();
    }
}
