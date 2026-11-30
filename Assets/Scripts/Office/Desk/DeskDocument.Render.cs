using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// The paper's look (DeskDocument's render half): the boxes' tints, the photo,
/// the stamps' prints, the marks and watermark, the paper's shape and depth,
/// its bend, the printed text, art, patches, seals and photo frame. The
/// paper's zone, scale, dock and drag stay in DeskDocument.cs.
/// Carved out of DeskDocument.cs by P0-A (pure move). Owner: DOC-LOOK.
/// The printed parts are laid on the sheet where they print, and baked onto
/// the paper's solid each frame (DeskDocument.Face, D82): print and face are
/// one surface. No word breaks across lines and an Arabic text is laid line
/// by line (TmpFormText.Unbreak, BUG-9, 37c); every paper is rigid (D82); a
/// hovered paper lifts instead of taking an outline (D15, IHoverLift); a
/// passport arrives shut and opens, on the press frame of a click on its
/// cover too (D3, PaperCover; GAME_FEEL_BIBLE A1).
/// </summary>
public sealed partial class DeskDocument : IHoverLift, IPointerDownHandler
{
    /// <summary>The passport's cover (shown on a booklet only; PaperCover: it arrives shut and opens on the desk).</summary>
    [SerializeField] private PaperCover cover;

    /// <summary>The paper's face art (ShowPaperArt's: baked under its print, DeskDocument.Face).</summary>
    private Texture2D _faceArt;

    /// <summary>The paper's outline in the quad's unit space (BuildDepth's: its contact shadow; a shut booklet's shadow lies under its data page alone).</summary>
    private List<(float x, float y)> _depthOutline = new List<(float x, float y)>();

    /// <inheritdoc />
    public void HoverLift(float share)
    {
        if (depth != null)
            depth.HoverLift(share);
    }

    /// <summary>A left press on the paper: a passport's shut cover swings open on the press frame (GAME_FEEL_BIBLE A1, PaperCover.Press); in inspect mode a press on a box picks it at once, as a press starts every other hold (a paper, a stamp), and a right-click or Esc lets it go (desk-interaction-33); the click to the front is the click's.</summary>
    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && cover != null)
            cover.Press();
        if (Inspecting && TakesLeft(eventData) && SlotUnder(eventData) >= 0)
            Click(eventData, SlotUnder(eventData));
    }

    /// <summary>A box's quad colour: the pick's colour, else the hover tint while hovered, else clear.</summary>
    private void ApplySlotTint(int slot)
    {
        if (slot < 0 || slot >= _slots.Count || _slots[slot].Highlight == null)
            return;
        RepaintFace();

        SlotView view = _slots[slot];
        Color colour = view.Picked ? view.PickColour
            : slot == _hoveredSlot && style != null ? style.hoverTint
            : view.MarkColour.a > 0f ? view.MarkColour
            : Inspecting ? inspectTint
            : Color.clear;
        _block ??= new MaterialPropertyBlock();
        view.Highlight.GetPropertyBlock(_block);
        _block.SetColor(BaseColorId, colour);
        view.Highlight.SetPropertyBlock(_block);
    }

    /// <summary>Shows the traveller's photo in the frame (tinted into the room's light); a null look hides the frame (a document without a photo).</summary>
    public void ShowPhoto(TravellerLook look, CharacterArt art, Color tint)
    {
        if (photoSlot != null)
            photoSlot.SetActive(look != null && _form != null && HasPhotoItem());
        if (photo != null)
        {
            photo.Show(look, art);
            photo.SetTint(tint);
        }
        RepaintFace();
    }

    /// <summary>The verdict's ink as the papers leave unstamped (redesign phase 27; the cheat menu's decision): <paramref name="impression"/> (a dater's print, DeskStampTray.Impression) at the next place of the form's stamp area.</summary>
    public void ShowVerdict(Texture2D impression) => Stamp(impression);

    /// <summary>
    /// Prints a dater's <paramref name="impression"/> on the paper (the desk
    /// machine spec §1: the dater's print, DaterImpressionArt; the paper owns
    /// it from here and destroys it with itself), at the impression's own
    /// aspect, turned <paramref name="tilt"/> degrees, centred at
    /// <paramref name="formPoint"/> (from the page's top-left, y down, in the
    /// paper's metres: where the dater's die pressed, over the boxes too) and
    /// kept whole on the page (StampSpots.AtPoint) or, without one (the
    /// verdict's ink as the papers leave), at the next place of its largest
    /// stamp area (StampSpots.Next: a passport's visa page, a form's footer
    /// box). Returns the mark's place, from the page's top-left in the
    /// paper's metres (an empty one on a paper that prints no form, or for
    /// no impression).
    /// </summary>
    public FaceRect Stamp(Texture2D impression, Vector2? formPoint = null, float tilt = 0f)
    {
        if (inkMark == null || _form == null || impression == null)
            return new FaceRect(0f, 0f, 0f, 0f);
        _impressions.Add(impression);
        float aspect = impression.height > 0 ? (float)impression.width / impression.height : 1f;
        FaceRect place = formPoint.HasValue ? StampSpots.AtPoint(_form, formPoint.Value.x / _scale, formPoint.Value.y / _scale, aspect) : StampSpots.Next(_form, _stamps, aspect);
        _stamps++;

        Renderer mark = _stamps == 1 ? inkMark : Instantiate(inkMark, inkMark.transform.parent);
        mark.name = $"Stamp_{_stamps}";
        Rect r = Local(place);
        mark.transform.localPosition = new Vector3(r.center.x, r.center.y, -InkLift);
        mark.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
        mark.transform.localScale = new Vector3(r.width, r.height, 1f);
        _block ??= new MaterialPropertyBlock();
        mark.GetPropertyBlock(_block);
        _block.SetTexture(BaseMapId, impression);
        _block.SetColor(BaseColorId, Color.white);
        mark.SetPropertyBlock(_block);
        mark.gameObject.SetActive(true);
        RepaintFace();
        return new FaceRect(place.XMin * _scale, place.YMin * _scale, place.XMax * _scale, place.YMax * _scale);
    }

    /// <summary>The verdict word a dater prints on this paper's form (FormStyleSO.approvedStamp, deniedStamp), in the reading language (UiText.DocumentWord).</summary>
    public string StampWord(bool approved) => UiText.DocumentWord(style == null ? (approved ? "APPROVED" : "DENIED") : approved ? style.approvedStamp : style.deniedStamp);

    /// <summary>A mark of the form named <paramref name="name"/> (an emblem, a watermark): a clone of the seal's quad over <paramref name="rect"/> showing <paramref name="texture"/> in <paramref name="ink"/>, <paramref name="lift"/> over the sheet; nothing without a texture or a seal quad.</summary>
    private Renderer PlaceMark(string name, FaceRect rect, Texture2D texture, Color ink, float lift)
    {
        if (seal == null || texture == null)
            return null;
        Renderer mark = Instantiate(seal, seal.transform.parent);
        mark.name = name;
        Rect r = Local(rect);
        mark.transform.localPosition = new Vector3(r.center.x, r.center.y, -lift);
        mark.transform.localScale = new Vector3(r.width, r.height, 1f);
        _block ??= new MaterialPropertyBlock();
        mark.GetPropertyBlock(_block);
        _block.SetTexture(BaseMapId, texture);
        _block.SetColor(BaseColorId, ink);
        mark.SetPropertyBlock(_block);
        mark.gameObject.SetActive(true);
        return mark;
    }

    /// <summary>A watermark (the travel documents spec, TD1) drawn just after the fills' layer (its own copy of the seal's material, one render queue later), so the boxes' fills never hide it; the lines and texts print over it.</summary>
    private void OverTheFills(Renderer mark)
    {
        if (mark == null || fills == null || !fills.TryGetComponent(out Renderer fillRenderer) || fillRenderer.sharedMaterial == null)
            return;
        _ownMarkMaterial ??= new Material(mark.sharedMaterial) { name = "Paper_Watermark", renderQueue = fillRenderer.sharedMaterial.renderQueue + 1 };
        mark.sharedMaterial = _ownMarkMaterial;
    }

    /// <summary>
    /// The paper's outline (the travel documents spec, TD1): a card's corners
    /// rounded by <paramref name="corner"/> (metres), every other paper the
    /// quad's own unit square, in the quad's unit space (the quad is scaled
    /// to the paper's size): its solid is built round it (WearSolid) and its
    /// contact shadow lies under it.
    /// </summary>
    private List<(float x, float y)> ShapePaper(float corner)
    {
        if (corner <= 0f || Size.x <= 0f || Size.y <= 0f)
            return PaperEdge.Rectangle(1f, 1f);
        return PaperSilhouette.Outline(Size.x, Size.y, corner).ConvertAll(p => (p.x / Size.x, p.y / Size.y));
    }

    /// <summary>
    /// The paper as a solid object (D82; DeskPaperDepth): it wears its
    /// <paramref name="kind"/>'s solid round <paramref name="outline"/> (the
    /// quad's unit space), its edges <paramref name="edge"/> (WearSolid), and
    /// its contact shadow lies under it.
    /// </summary>
    private void BuildDepth(List<(float x, float y)> outline, PaperKind kind, Color edge)
    {
        _kind = kind;
        _depthOutline = outline ?? new List<(float x, float y)>();
        if (depth != null && _config != null)
        {
            WearSolid(kind, _depthOutline, edge);
            depth.Build(_depthOutline, Thickness, Size, _config);
        }
        ShowCover(kind);
    }

    /// <summary>The passport's cover on a booklet (shut: it arrives closed, PaperCover opens it on the desk): its front half's solid on the hinge; none on any other paper.</summary>
    private void ShowCover(PaperKind kind)
    {
        if (cover == null)
            return;
        if (kind != PaperKind.Booklet || _form == null)
        {
            cover.Hide();
            return;
        }
        string emblem = null;
        string title = null;
        foreach (FormItem item in _form.Items)
        {
            if (item.Kind == FormItemKind.Watermark && !Seals.TryParse(item.Text, out _))
                emblem = item.Text;
            else if (item.Kind == FormItemKind.Text && item.Role == FormTextRole.Title && title == null)
                title = item.Text;
        }
        cover.Arrive(this, drag, SpineY(), Size, CoverInk(), string.IsNullOrEmpty(emblem) ? null : EmblemArt.Texture(emblem), BookletParts().front, textTemplate, title, Thickness);
    }

    /// <summary>
    /// A booklet shut (<paramref name="shut"/>: its cover over the data page,
    /// PaperCover) or open: shut, its contact shadow lies under the data page
    /// alone and the visa page takes no pointer: the sheet's box (the
    /// click's, the hover's and the drag's) covers the data page alone
    /// (ShutBox) and every printed part's box over the
    /// <paramref name="spine"/> (sheet metres) is off (DOC-LOOK review, S3);
    /// open, all of it takes the pointer again. What shows needs nothing
    /// here: the front half's solid lies over the data page (D82).
    /// </summary>
    public void ShowShut(bool shut, float spine)
    {
        float h = Mathf.Max(Size.y, 1e-4f);
        if (depth != null && _config != null)
            depth.Build(shut ? PaperEdge.Rectangle(1f, spine / h + 0.5f).ConvertAll(p => (p.x, p.y + (spine / h - 0.5f) / 2f)) : _depthOutline, Thickness, Size, _config);
        if (sheet == null)
            return;
        if (sheet.TryGetComponent(out BoxCollider box))
        {
            (float centre, float tall) = shut ? ShutBox.Keep(0f, Size.y, spine, true) : (0f, Size.y);
            box.center = new Vector3(box.center.x, centre, box.center.z);
            box.size = new Vector3(box.size.x, tall, box.size.z);
        }
        foreach (Transform part in sheet)
        {
            if ((paperQuad != null && part == paperQuad.transform) || (cover != null && part == cover.transform))
                continue;
            foreach (Collider c in part.GetComponentsInChildren<Collider>(true))
                ShutOut(c, shut && OverSpine(c.transform, spine));
        }
    }

    /// <summary>The printed parts' boxes a shut booklet turned off (ShowShut: over its spine); only these come back on as it opens.</summary>
    private readonly HashSet<Collider> _shutOut = new HashSet<Collider>();

    /// <summary>True when <paramref name="part"/> lies over the booklet's <paramref name="spine"/> (sheet metres): on the visa page.</summary>
    private bool OverSpine(Transform part, float spine) => sheet.InverseTransformPoint(part.position).y > spine;

    /// <summary>Turns a printed part's box off (<paramref name="off"/>) while its booklet is shut, or back on once it opens when ShowShut turned it off.</summary>
    private void ShutOut(Collider box, bool off)
    {
        if (off && box.enabled)
        {
            box.enabled = false;
            _shutOut.Add(box);
        }
        else if (!off && _shutOut.Remove(box))
            box.enabled = true;
    }

    // ---------------- Printing ----------------

    /// <summary>Prints one text item: a clone of the template in its role's style and ink, over its rectangle, shrunk just enough that its widest word fits its box (TmpFormText.WordFit, measured at the layout's scale), as on the PC; on a document drawn on its <paramref name="art"/>, in the art's fonts and inks, centred down its place and shrunk to fit it (TmpFormText.OnArt); then no word breaks across lines and an Arabic text is laid line by line (TmpFormText.Unbreak, BUG-9, 37c).</summary>
    private void Print(FormItem item, FormArt art)
    {
        TextMeshPro text = Instantiate(textTemplate, textTemplate.transform.parent);
        text.name = item.Role.ToString();
        float fit = art != null ? 1f : TmpFormText.WordFit(textTemplate, item.Text, item.Role, item.Size, item.Rect.Width);
        TmpFormText.Style(text, item.Role, item.Size * _scale * fit);
        text.text = item.Text;
        text.color = style.Ink(item.Role);
        text.alignment = item.Align == FormTextAlign.Right ? TextAlignmentOptions.TopRight
            : item.Align == FormTextAlign.Centre ? TextAlignmentOptions.Top
            : TextAlignmentOptions.TopLeft;
        FormItem laid = art != null ? TmpFormText.OnArt(text, item, style, art, textTemplate) : item;
        Rect r = Local(laid.Rect);
        text.rectTransform.sizeDelta = new Vector2(r.width, r.height);
        TmpFormText.Unbreak(text, r.width);
        text.rectTransform.localPosition = new Vector3(r.center.x, r.center.y, -TextLift);
        text.GetComponent<MeshRenderer>().enabled = true;
    }

    /// <summary>
    /// The paper's art when delivered (redesign phase 27, ArtSlots): its kind's
    /// face by <paramref name="formNumber"/> (a passport's for its holder's
    /// nation, <paramref name="issuer"/>, first), else the agency's plain face, on
    /// the paper quad (on the counter or the desk: the block outlives the
    /// reading material's swap); without a face, the look's paper <paramref name="tint"/> (the
    /// document design spec, D1, already leaned to the nation) on a plain sheet,
    /// else white leaned to the issuing nation (<paramref name="nationStock"/>); the photo frame's art over
    /// the photo; the agency seal's on the seal. A missing file keeps the
    /// placeholder paper, the grey frame and the code-drawn ring.
    /// </summary>
    private void ShowPaperArt(string formNumber, string issuer, Color? tint, Color nationStock, bool onArt, bool clean)
    {
        _block ??= new MaterialPropertyBlock();
        Texture2D face = paperQuad != null ? SlotArt.Texture(ArtSlots.PaperFaces(formNumber, issuer, clean)) : null;
        // the face art is baked under the print (DeskDocument.Face): a face, else the look's tint on a plain sheet
        _faceArt = face != null ? face : tint != null ? Texture2D.whiteTexture : null;
        _faceTint = face == null && tint != null ? tint.Value : nationStock;

        Texture2D frame = photoFrame != null ? SlotArt.Texture(new[] { onArt ? ArtSlots.PhotoHolo : ArtSlots.PhotoFrame }) : null;
        if (frame != null)
        {
            photoFrame.GetPropertyBlock(_block);
            _block.SetTexture(BaseMapId, frame);
            photoFrame.SetPropertyBlock(_block);
            photoFrame.gameObject.SetActive(true);
        }

        Texture2D mark = seal != null ? SlotArt.Texture(new[] { ArtSlots.AgencySeal }) : null;
        if (mark != null)
        {
            seal.GetPropertyBlock(_block);
            _block.SetTexture(BaseMapId, mark);
            seal.SetPropertyBlock(_block);
        }
    }

    /// <summary>
    /// A patch of the blank face (FormItemKind.Patch; ArtSlots.PaperBlank)
    /// over <paramref name="rect"/>: a clone of the seal's quad just over the
    /// paper showing that piece of <paramref name="blank"/> (its texture's
    /// scale and offset), so a field not introduced yet shows no label on its
    /// art. Nothing without the blank face.
    /// </summary>
    private void PlacePatch(FaceRect rect, Texture2D blank)
    {
        if (seal == null || blank == null)
            return;
        Renderer patch = Instantiate(seal, seal.transform.parent);
        patch.name = "Patch";
        Rect r = Local(rect);
        patch.transform.localPosition = new Vector3(r.center.x, r.center.y, -SealLift);
        patch.transform.localScale = new Vector3(r.width, r.height, 1f);
        float w = rect.Width / _form.Width, h = rect.Height / _form.PageHeight;
        _block ??= new MaterialPropertyBlock();
        patch.GetPropertyBlock(_block);
        _block.SetTexture(BaseMapId, blank);
        _block.SetVector(BaseMapStId, new Vector4(w, h, rect.XMin / _form.Width, 1f - rect.YMax / _form.PageHeight));
        _block.SetColor(BaseColorId, Color.white);
        patch.SetPropertyBlock(_block);
        patch.gameObject.SetActive(true);
    }

    /// <summary>
    /// The seal: its quad over the header's seal rectangle, faint (the
    /// agency's), or, for a seal the form names (the issuing office's, the
    /// document design spec D4; its value Seals.Describe's words), its
    /// outline (SealArt) in its ink with its legend printed in the middle.
    /// </summary>
    private void PlaceSeal(FormItem item)
    {
        if (seal == null)
            return;
        Rect r = Local(item.Rect);
        seal.transform.localPosition = new Vector3(r.center.x, r.center.y, -SealLift);
        seal.transform.localScale = new Vector3(r.width, r.height, 1f);
        _block ??= new MaterialPropertyBlock();
        seal.GetPropertyBlock(_block);
        bool office = Seals.TryParse(item.Text, out Seal mark);
        if (office)
        {
            _block.SetTexture(BaseMapId, SealArt.Texture(mark.Shape));
            _block.SetColor(BaseColorId, SealArt.Ink(mark.Ink));
        }
        else
        {
            _block.SetColor(BaseColorId, style.seal);
        }
        seal.SetPropertyBlock(_block);
        seal.gameObject.SetActive(true);
        if (office)
            PrintLegend(r, mark);
    }

    /// <summary>A seal's legend: a clone of the text template in bold capitals and the seal's ink, centred in <paramref name="r"/> (the seal's local rectangle).</summary>
    private void PrintLegend(Rect r, Seal mark)
    {
        TextMeshPro text = Instantiate(textTemplate, textTemplate.transform.parent);
        text.name = "SealLegend";
        TmpFormText.Style(text, FormTextRole.Title, r.height * SealArt.LegendShare);
        text.text = mark.Legend;
        text.color = SealArt.Ink(mark.Ink);
        text.alignment = TextAlignmentOptions.Center;
        text.rectTransform.sizeDelta = new Vector2(r.width, r.height);
        text.rectTransform.localPosition = new Vector3(r.center.x, r.center.y, -TextLift);
        text.GetComponent<MeshRenderer>().enabled = true;
    }

    /// <summary>The photo frame over the photo's rectangle (its quad is PhotoAspect by 1, so it scales by the height). A <paramref name="cover"/> over 1 (the art's window is narrower than 4:5): the frame is as tall as the window (cover times the box) and the photo is cropped at its sides to fill it, not fitted with the art's window showing above and below.</summary>
    private void PlacePhoto(FaceRect rect, float cover)
    {
        if (photoSlot == null)
            return;
        Rect r = Local(rect);
        cover = Mathf.Max(1f, cover);
        photoSlot.transform.localPosition = new Vector3(r.center.x, r.center.y, -PhotoLift);
        photoSlot.transform.localScale = new Vector3(r.height, r.height * cover, 1f);
        if (photo != null)
        {
            Transform portrait = photo.transform;
            _portraitScale ??= portrait.localScale;
            portrait.localScale = new Vector3(_portraitScale.Value.x * cover, _portraitScale.Value.y, _portraitScale.Value.z);
            photo.SetCover(cover);
        }
        _keys.Add(Share(r));
    }

    /// <summary>The photo's local scale as built (the slot is taller by the cover, so PlacePhoto widens the portrait by it to keep the cropped photo's proportions).</summary>
    private Vector3? _portraitScale;

    /// <summary>True when the placed form prints a photo.</summary>
    private bool HasPhotoItem()
    {
        foreach (FormItem item in _form.Items)
            if (item.Kind == FormItemKind.Photo)
                return true;
        return false;
    }

    /// <summary>Collects coloured quads (FormPaint's) in the sheet's plane into one mesh.</summary>
    private sealed class MeshBuilder
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Color> _colours = new List<Color>();
        private readonly List<int> _triangles = new List<int>();
        private float _z;

        /// <summary>A filled rectangle.</summary>
        public void Rect(Rect r, Color colour)
        {
            if (r.width <= 0f || r.height <= 0f)
                return;
            int v = _vertices.Count;
            _vertices.Add(new Vector3(r.xMin, r.yMin, 0f));
            _vertices.Add(new Vector3(r.xMin, r.yMax, 0f));
            _vertices.Add(new Vector3(r.xMax, r.yMax, 0f));
            _vertices.Add(new Vector3(r.xMax, r.yMin, 0f));
            for (int i = 0; i < 4; i++)
                _colours.Add(colour);
            _triangles.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
        }

        /// <summary>Puts the quads into <paramref name="filter"/>'s mesh, <paramref name="lift"/> above the sheet.</summary>
        public void Apply(MeshFilter filter, float lift)
        {
            if (filter == null)
                return;
            _z = -lift;
            for (int i = 0; i < _vertices.Count; i++)
                _vertices[i] = new Vector3(_vertices[i].x, _vertices[i].y, _z);
            var mesh = new Mesh { name = filter.name };
            mesh.SetVertices(_vertices);
            mesh.SetColors(_colours);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
        }
    }
}
