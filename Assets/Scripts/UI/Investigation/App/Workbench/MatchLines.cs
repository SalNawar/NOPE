using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The line between two compared values (the PC workbench spec §4.1; the
/// prototype's labelled line, Papers, Please style), drawn over the two
/// panes: a curve from the side of each value's box facing the other one,
/// dots at both ends, the two boxes outlined, all in the result's colour,
/// and its label on a plate in the result's colour: in the gutter between
/// the two panes while both show (where the line crosses it, so it never sits
/// on a document's field labels; wave 5 A3), else at the curve's middle.
/// While a value is held the
/// line runs dashed, in the holding colour, from the held box to the
/// pointer, only while the desktop takes input (BUG-58a: no line chasing
/// the office's mouse across the desk CRT's clone). It follows the boxes (a
/// page scrolled, a pane resized) and hides while either box is out of its
/// pane's view, redrawing only when what it draws moved (BUG-65j: nothing
/// is rebuilt or allocated on a frame where nothing changed). Draws nothing
/// by itself: MatchBoard says what to draw. Never a raycast target. On the
/// PC's Lens screen (pointerLine off, dashResults on) a held value shows its
/// outline only, a result is a dashed line, and no label sits on it (the
/// answer plate says the answer).
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class MatchLines : MaskableGraphic
{
    [Header("Label")]
    /// <summary>The label's plate (its colour is the line's).</summary>
    [SerializeField] private Image labelPlate;

    /// <summary>The label's text (white on the plate).</summary>
    [SerializeField] private TMP_Text labelText;

    /// <summary>The right pane: while it shows, the label sits in the gutter between the panes (the line layer's middle).</summary>
    [SerializeField] private GameObject gutterPane;

    /// <summary>The label plate's width in the gutter (its words wrap onto two or three lines; never narrower than its widest word).</summary>
    [SerializeField, Min(1f)] private float gutterLabelWidth = 112f;

    [Header("Look (the theme's: ApplyTheme)")]
    /// <summary>A match, a rule met, a date that holds.</summary>
    [SerializeField] private Color matchColour = new Color(0.184f, 0.369f, 0.2f, 1f);

    /// <summary>A difference, a rule broken, a date that fails.</summary>
    [SerializeField] private Color differColour = new Color(0.604f, 0.18f, 0.173f, 1f);

    /// <summary>A note: nothing logged (dashed).</summary>
    [SerializeField] private Color infoColour = new Color(0.435f, 0.431f, 0.416f, 1f);

    /// <summary>The held value and the dashed line to the pointer.</summary>
    [SerializeField] private Color holdColour = new Color(0.122f, 0.424f, 0.624f, 1f);

    /// <summary>A hint's colour (BUG-47b: a difference that proves nothing is amber and dashed, never the proof's red).</summary>
    [SerializeField] private Color hintColour = new Color(0.78f, 0.53f, 0.12f, 1f);

    /// <summary>True: a note's line (nothing logged) is dashed, as the PC draws it; false (the desk's line over the office, Saleh 2026-10-06): every result's line is solid, so a dashed line only ever means a value held, following the pointer.</summary>
    [SerializeField] private bool dashNotes = true;

    /// <summary>True (the desk's): a held value draws a dashed line to the pointer. False (the PC's Lens screen): a held value shows its outline only.</summary>
    [SerializeField] private bool pointerLine = true;

    /// <summary>True (the PC's Lens screen): every result's line is dashed, whatever its look. False (the desk's): as dashNotes says.</summary>
    [SerializeField] private bool dashResults;

    [Header("Geometry (desktop units)")]
    /// <summary>The line's width.</summary>
    [SerializeField, Min(1f)] private float width = 3f;

    /// <summary>A box's outline width.</summary>
    [SerializeField, Min(1f)] private float outline = 2f;

    /// <summary>An end dot's size.</summary>
    [SerializeField, Min(1f)] private float dot = 9f;

    /// <summary>A dash and its gap along a dashed line.</summary>
    [SerializeField] private Vector2 dash = new Vector2(12f, 9f);

    private const int Samples = 48;
    private readonly Vector3[] _corners = new Vector3[4];
    private readonly Vector2[] _points = new Vector2[Samples + 1];
    private RectTransform _a;
    private RectTransform _b;
    private FindingLook _look;

    /// <summary>True when the line's difference is only a hint (FindingShades).</summary>
    private bool _hint;
    private bool _holding;

    /// <summary>False while an end is off the screen (the desk's edge marker): the boxes and dots show, the line does not, so it never runs across the papers to a marker.</summary>
    private bool _stroke = true;
    private bool _drawn;

    /// <summary>The desktop's raycaster (on only while the desktop takes input): the held value's line follows the pointer only then.</summary>
    private GraphicRaycaster _input;

    /// <summary>What was last drawn (the boxes' rects, the pointer, their visibility), so a frame where none moved redraws nothing.</summary>
    private Rect _drawnA, _drawnB;
    private Vector2 _drawnPointer;
    private int _drawnShape = -1;

    /// <summary>The label's widest word, measured once per label (and gutter) change.</summary>
    private float _widest;
    private bool _widestKnown;

    /// <summary>True while a line or a held value is drawn.</summary>
    public bool Showing => _drawn;

    /// <summary>The theme's colours (CultureThemeService, from the FindingMatch, FindingDiffer, Info and Holding roles' inks).</summary>
    public void ApplyTheme(Color match, Color differ, Color info, Color hold)
    {
        matchColour = match;
        differColour = differ;
        infoColour = info;
        holdColour = hold;
        SetVerticesDirty();
    }

    /// <summary>Joins the boxes <paramref name="a"/> and <paramref name="b"/> with a line of <paramref name="look"/> labelled <paramref name="label"/>; a <paramref name="hint"/> (a difference that proves nothing) is amber and dashed.</summary>
    public void ShowLink(RectTransform a, RectTransform b, FindingLook look, string label, bool hint = false, bool stroke = true)
    {
        string text = label ?? string.Empty;
        bool same = _a == a && _b == b && _look == look && _hint == hint && _stroke == stroke && !_holding && (labelText == null || labelText.text == text);
        _a = a;
        _b = b;
        _look = look;
        _hint = hint;
        _stroke = stroke;
        _holding = false;
        if (labelText != null && labelText.text != text)
        {
            labelText.text = text;
            _widestKnown = false;
        }
        if (!same)
            Refresh();
    }

    /// <summary>Draws the held box <paramref name="held"/> (null: held somewhere off the PC, nothing to draw) and the dashed line from it to the pointer.</summary>
    public void ShowHold(RectTransform held)
    {
        bool same = _holding && _a == held;
        _a = held;
        _b = null;
        _holding = true;
        if (!same)
            Refresh();
    }

    /// <summary>Draws nothing.</summary>
    public void Clear()
    {
        _a = null;
        _b = null;
        _holding = false;
        Refresh();
    }

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    /// <summary>The boxes move with their pages: redrawn on a frame where a box, the pointer (while holding) or their visibility changed.</summary>
    private void LateUpdate()
    {
        if ((_a != null || _drawn) && Moved())
            Refresh();
    }

    /// <summary>True when what the line is drawn from changed since it was last drawn (and remembers it).</summary>
    private bool Moved()
    {
        bool va = Visible(_a), vb = !_holding && Visible(_b);
        Vector2 pointer = default;
        bool pointed = _holding && va && pointerLine && TryPointer(out pointer);
        int shape = (_holding ? 1 : 0) | (va ? 2 : 0) | (vb ? 4 : 0) | (pointed ? 8 : 0);
        Rect ra = va ? Local(_a) : default, rb = vb ? Local(_b) : default;
        bool moved = shape != _drawnShape || ra != _drawnA || rb != _drawnB || (pointed && pointer != _drawnPointer);
        _drawnShape = shape;
        _drawnA = ra;
        _drawnB = rb;
        _drawnPointer = pointer;
        return moved;
    }

    /// <summary>Redraws the mesh and places the label.</summary>
    private void Refresh()
    {
        SetVerticesDirty();
        bool link = !_holding && Visible(_a) && Visible(_b);
        bool plateOn = link && labelText != null && !string.IsNullOrEmpty(labelText.text); // the desk's line has no label
        if (labelPlate != null && labelPlate.gameObject.activeSelf != plateOn)
            labelPlate.gameObject.SetActive(plateOn);
        if (!link || labelPlate == null)
            return;
        labelPlate.color = Colour(_look);
        Rect ra = Local(_a), rb = Local(_b);
        Route(End(ra, rb.center.x), End(rb, ra.center.x));
        var plate = (RectTransform)labelPlate.transform;
        bool gutter = gutterPane != null && gutterPane.activeInHierarchy;
        if (plate.TryGetComponent(out ContentSizeFitter fit))
            fit.horizontalFit = gutter ? ContentSizeFitter.FitMode.Unconstrained : ContentSizeFitter.FitMode.PreferredSize;
        if (gutter)
        {
            if (!_widestKnown)
            {
                _widest = WidestWord();
                _widestKnown = true;
            }
            plate.sizeDelta = new Vector2(Mathf.Max(gutterLabelWidth, _widest + 14f), plate.sizeDelta.y);
        }
        plate.anchoredPosition = gutter ? GutterPoint(rectTransform.rect, plate.rect.height) : _points[Samples / 2];
    }

    /// <summary>The label's widest word at its size (the gutter's plate is never narrower, so a word wraps whole).</summary>
    private float WidestWord()
    {
        float widest = 0f;
        if (labelText != null && !string.IsNullOrEmpty(labelText.text))
            foreach (string word in labelText.text.Split(' '))
                widest = Mathf.Max(widest, labelText.GetPreferredValues(word, float.PositiveInfinity, float.PositiveInfinity).x);
        return widest;
    }

    /// <summary>Where the label sits in the gutter: on the gutter's middle, at the height the curve crosses it (the curve's middle when it does not), kept inside the panes.</summary>
    private Vector2 GutterPoint(Rect area, float plateHeight)
    {
        float x = area.center.x, y = _points[Samples / 2].y, best = float.MaxValue;
        for (int i = 0; i <= Samples; i++)
        {
            float dx = Mathf.Abs(_points[i].x - x);
            if (dx < best && dx < 24f)
            {
                best = dx;
                y = _points[i].y;
            }
        }
        float half = plateHeight / 2f + 4f;
        return new Vector2(x, Mathf.Clamp(y, area.yMin + half, area.yMax - half));
    }

    /// <summary>The line, its dots and the outlined boxes (or the held box and the dashed line to the pointer).</summary>
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        _drawn = false;
        if (_holding)
        {
            if (!Visible(_a))
                return;
            Rect held = Local(_a);
            Color c = holdColour;
            Box(vh, held, c);
            if (pointerLine && TryPointer(out Vector2 pointer))
            {
                Vector2 from = Anchor(held, pointer.x);
                Curve(from, pointer);
                Stroke(vh, c, true);
                Dot(vh, from, c);
                Dot(vh, pointer, c, 0.7f);
            }
            _drawn = true;
            return;
        }
        if (!Visible(_a) || !Visible(_b))
            return;
        Rect ra = Local(_a), rb = Local(_b);
        Color colour = Colour(_look);
        Vector2 p = End(ra, rb.center.x), q = End(rb, ra.center.x);
        Route(p, q);
        if (_stroke)
            Stroke(vh, colour, dashResults || (dashNotes && _look == FindingLook.Info) || IsHint);
        Box(vh, ra, colour);
        Box(vh, rb, colour);
        Dot(vh, p, colour);
        Dot(vh, q, colour);
        _drawn = true;
    }

    /// <summary>The colour of a result.</summary>
    private Color Colour(FindingLook look) => look == FindingLook.Match ? matchColour : look == FindingLook.Differ ? (_hint ? hintColour : differColour) : infoColour;

    /// <summary>True while the line shows a hint (a difference that proves nothing).</summary>
    private bool IsHint => _hint && _look == FindingLook.Differ;

    /// <summary>True when the box is on screen: alive, shown, and its centre inside the view its page scrolls in.</summary>
    private bool Visible(RectTransform box)
    {
        if (box == null || !box.gameObject.activeInHierarchy)
            return false;
        RectMask2D clip = box.GetComponentInParent<RectMask2D>();
        if (clip == null)
            return true;
        box.GetWorldCorners(_corners);
        Vector3 centre = (_corners[0] + _corners[2]) / 2f;
        var view = (RectTransform)clip.transform;
        Vector2 local = view.InverseTransformPoint(centre);
        return view.rect.Contains(local);
    }

    /// <summary>A box's rect in this graphic's space.</summary>
    private Rect Local(RectTransform box)
    {
        box.GetWorldCorners(_corners);
        Vector2 min = rectTransform.InverseTransformPoint(_corners[0]);
        Vector2 max = rectTransform.InverseTransformPoint(_corners[2]);
        return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
    }

    /// <summary>Where a link leaves the box: its side's middle; on the desk (pointerLine) just outside the outline, so the end dot never covers the first letter of a value.</summary>
    private Vector2 End(Rect box, float towardX)
    {
        Vector2 at = Anchor(box, towardX);
        return pointerLine ? at + Vector2.right * ((towardX >= box.center.x ? 1f : -1f) * (outline + dot / 2f)) : at;
    }

    /// <summary>The middle of the box's side facing <paramref name="towardX"/>.</summary>
    private static Vector2 Anchor(Rect box, float towardX) => new Vector2(towardX >= box.center.x ? box.xMax : box.xMin, box.center.y);

    /// <summary>The pointer in this graphic's space (the desktop canvas's camera maps the screen).</summary>
    private bool TryPointer(out Vector2 local)
    {
        local = default;
        Mouse mouse = Mouse.current;
        if (mouse == null || canvas == null)
            return false;
        if (_input == null)
            _input = canvas.rootCanvas.GetComponent<GraphicRaycaster>();
        if (_input == null || !_input.enabled)
            return false; // the desktop takes no input: the PC is closed, and the office's mouse is not the PC's
        Camera cam = canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, mouse.position.ReadValue(), cam, out local);
    }

    /// <summary>
    /// The link's path from <paramref name="p"/> to <paramref name="q"/>: when the two lie on the two sides of the screen's middle (the gutter between the panes), it runs
    /// along p's row to the gutter, down the gutter and along q's row, so it crosses no value box between the two panes; else the curve.
    /// </summary>
    private void Route(Vector2 p, Vector2 q)
    {
        float gx = rectTransform.rect.center.x;
        if (!(p.x < gx && gx < q.x) && !(q.x < gx && gx < p.x))
        {
            Curve(p, q);
            return;
        }
        Vector2 a = new Vector2(gx, p.y), b = new Vector2(gx, q.y);
        float l1 = Vector2.Distance(p, a), l2 = Vector2.Distance(a, b), total = l1 + l2 + Vector2.Distance(b, q);
        for (int i = 0; i <= Samples; i++)
        {
            float d = total * i / Samples;
            _points[i] = d <= l1 ? Vector2.Lerp(p, a, l1 > 0f ? d / l1 : 0f) : d <= l1 + l2 ? Vector2.Lerp(a, b, l2 > 0f ? (d - l1) / l2 : 0f) : Vector2.Lerp(b, q, (d - l1 - l2) / Mathf.Max(0.0001f, total - l1 - l2));
        }
    }

    /// <summary>Samples the curve from <paramref name="p"/> to <paramref name="q"/> (horizontal tangents, as the prototype's) into the points.</summary>
    private void Curve(Vector2 p, Vector2 q)
    {
        float dx = Mathf.Max(40f, Mathf.Abs(q.x - p.x) * 0.45f) * (q.x >= p.x ? 1f : -1f);
        Vector2 c1 = p + new Vector2(dx, 0f), c2 = q - new Vector2(dx, 0f);
        for (int i = 0; i <= Samples; i++)
        {
            float t = i / (float)Samples, u = 1f - t;
            _points[i] = u * u * u * p + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * q;
        }
    }

    /// <summary>The sampled curve as a strip of quads (<paramref name="dashed"/>: dashes and gaps along its length).</summary>
    private void Stroke(VertexHelper vh, Color c, bool dashed)
    {
        float along = 0f, period = dash.x + dash.y;
        for (int i = 0; i < Samples; i++)
        {
            Vector2 a = _points[i], b = _points[i + 1];
            float length = Vector2.Distance(a, b);
            bool on = !dashed || (along % period) < dash.x;
            along += length;
            if (on && length > 0.01f)
                Segment(vh, a, b, c);
        }
    }

    /// <summary>One straight piece of the stroke.</summary>
    private void Segment(VertexHelper vh, Vector2 a, Vector2 b, Color c)
    {
        Vector2 n = (b - a).normalized;
        Vector2 side = new Vector2(-n.y, n.x) * (width / 2f);
        Vector2 ext = n * (width / 2f);
        Quad(vh, a - ext - side, a - ext + side, b + ext + side, b + ext - side, c);
    }

    /// <summary>A box's outline, just outside it.</summary>
    private void Box(VertexHelper vh, Rect r, Color c)
    {
        float w = outline;
        Rect o = Rect.MinMaxRect(r.xMin - w, r.yMin - w, r.xMax + w, r.yMax + w);
        Quad(vh, new Vector2(o.xMin, o.yMax - w), new Vector2(o.xMin, o.yMax), new Vector2(o.xMax, o.yMax), new Vector2(o.xMax, o.yMax - w), c);
        Quad(vh, new Vector2(o.xMin, o.yMin), new Vector2(o.xMin, o.yMin + w), new Vector2(o.xMax, o.yMin + w), new Vector2(o.xMax, o.yMin), c);
        Quad(vh, new Vector2(o.xMin, o.yMin), new Vector2(o.xMin, o.yMax), new Vector2(o.xMin + w, o.yMax), new Vector2(o.xMin + w, o.yMin), c);
        Quad(vh, new Vector2(o.xMax - w, o.yMin), new Vector2(o.xMax - w, o.yMax), new Vector2(o.xMax, o.yMax), new Vector2(o.xMax, o.yMin), c);
    }

    /// <summary>An end dot (an octagon) at <paramref name="at"/>.</summary>
    private void Dot(VertexHelper vh, Vector2 at, Color c, float scale = 1f)
    {
        float r = dot * scale / 2f;
        int start = vh.currentVertCount;
        vh.AddVert(at, c, Vector4.zero);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            vh.AddVert(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, c, Vector4.zero);
        }
        for (int i = 0; i < 8; i++)
            vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 8);
    }

    /// <summary>A quad from four corners in order.</summary>
    private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colour)
    {
        int start = vh.currentVertCount;
        vh.AddVert(a, colour, Vector4.zero);
        vh.AddVert(b, colour, Vector4.zero);
        vh.AddVert(c, colour, Vector4.zero);
        vh.AddVert(d, colour, Vector4.zero);
        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start + 2, start + 3, start);
    }
}
