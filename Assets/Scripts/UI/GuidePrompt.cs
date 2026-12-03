using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The guide's prompt on the office overlay (Saleh 2026-10-06: "short,
/// skippable, step-by-step prompts that point at the real thing on screen"):
/// a plate at the top left (a header, one line, and its Skip or Got it
/// button) and an arrow that points at the real thing, placed by the guide
/// director every frame over a world point (through the office camera:
/// OverlayProjection; none while the point is off the screen) or over an
/// overlay control. Only the
/// buttons take clicks, so the prompt never blocks the desk. The director
/// decides what shows; this only draws it.
/// </summary>
public sealed class GuidePrompt : MonoBehaviour
{
    /// <summary>The plate (its header, line and buttons; raycast off but for the buttons).</summary>
    [SerializeField] private RectTransform plate;

    /// <summary>The plate's header ("TUTORIAL 2/8", "NEW TODAY", "PRACTICE").</summary>
    [SerializeField] private TMP_Text header;

    /// <summary>The header's pill (the UI kit's: red over a tutorial step, green over a moment or a practice; optional).</summary>
    [SerializeField] private Image headerPill;

    /// <summary>The UI kit the pill's faces come from (optional).</summary>
    [SerializeField] private UiKitSO kit;

    /// <summary>The plate's line.</summary>
    [SerializeField] private TMP_Text line;

    /// <summary>Skip the tutorial (shown with a tutorial step).</summary>
    [SerializeField] private Button skipButton;

    /// <summary>Got it: dismisses a moment, a practice or the tutorial's last line.</summary>
    [SerializeField] private Button okButton;

    /// <summary>The arrow (anchors and pivot (0.5, 0.5) under this full-screen host), its tip at its bottom.</summary>
    [SerializeField] private RectTransform arrow;

    /// <summary>How far above its target the arrow sits (canvas reference px), and how far it bobs.</summary>
    [SerializeField] private float arrowLift = 52f, arrowBob = 8f;

    private RectTransform _canvasRect;

    /// <summary>Raised by Skip.</summary>
    public event Action Skipped;

    /// <summary>Raised by Got it.</summary>
    public event Action Acknowledged;

    /// <summary>True while the plate shows.</summary>
    public bool IsShown => plate != null && plate.gameObject.activeSelf;

    /// <summary>The plate's header as shown (the probe and the audit read it).</summary>
    public string Header => header != null ? header.text : string.Empty;

    /// <summary>The plate's line as shown.</summary>
    public string Line => line != null ? line.text : string.Empty;

    /// <summary>True while the arrow shows.</summary>
    public bool ArrowShown => arrow != null && arrow.gameObject.activeSelf;

    /// <summary>The arrow's place on the overlay (canvas reference px from the centre), for the probe.</summary>
    public Vector2 ArrowAt => arrow != null ? arrow.anchoredPosition : Vector2.zero;

    private void Awake()
    {
        _canvasRect = OverlayProjection.CanvasRectOf(this);
        if (skipButton != null)
            skipButton.onClick.AddListener(() => Skipped?.Invoke());
        if (okButton != null)
            okButton.onClick.AddListener(() => Acknowledged?.Invoke());
        Hide();
    }

    /// <summary>A paper lifted to read keeps the Skip button off its print (documents-27): it fades to nothing and takes no press.</summary>
    private void Update()
    {
        if (skipButton == null)
            return;
        if (!skipButton.TryGetComponent(out CanvasGroup group))
            group = skipButton.gameObject.AddComponent<CanvasGroup>();
        bool lifted = DeskDocument.ReadLifted;
        group.alpha = lifted ? 0f : 1f;
        group.blocksRaycasts = !lifted;
    }

    /// <summary>Shows the plate with <paramref name="headerText"/> and <paramref name="lineText"/>, its Skip button when <paramref name="skip"/>, else its Got it button; with <paramref name="buttons"/> false neither (a reminder that leaves by itself).</summary>
    public void Show(string headerText, string lineText, bool skip, bool buttons = true)
    {
        if (plate == null)
            return;
        if (header != null)
            header.text = headerText ?? string.Empty;
        if (kit != null)
            kit.Show(headerPill, UiKitNames.GuidePill(skip));
        if (line != null)
            line.text = lineText ?? string.Empty;
        if (skipButton != null)
            skipButton.gameObject.SetActive(buttons && skip);
        if (okButton != null)
            okButton.gameObject.SetActive(buttons && !skip);
        plate.gameObject.SetActive(true);
    }

    /// <summary>Hides the plate and the arrow.</summary>
    public void Hide()
    {
        if (plate != null)
            plate.gameObject.SetActive(false);
        HideArrow();
    }

    /// <summary>Hides the arrow (no target on screen).</summary>
    public void HideArrow()
    {
        if (arrow != null)
            arrow.gameObject.SetActive(false);
    }

    /// <summary>Hides the arrow while it lies over <paramref name="cover"/> (screen px, y up: a paper lifted to read, drawn in the world under this overlay). The arrow shows again the frame the cover is gone.</summary>
    public void HideArrowOver(Rect cover)
    {
        if (!ArrowShown)
            return;
        arrow.GetWorldCorners(_corners);
        var box = Rect.MinMaxRect(Mathf.Min(_corners[0].x, _corners[2].x), Mathf.Min(_corners[0].y, _corners[2].y), Mathf.Max(_corners[0].x, _corners[2].x), Mathf.Max(_corners[0].y, _corners[2].y));
        if (cover.Overlaps(box))
            HideArrow();
    }

    /// <summary>The share of the lift an arrow keeps when it points at a small thing (<c>near</c>: a paper on the counter).</summary>
    private const float NearShare = 0.45f;

    /// <summary>Points the arrow down at <paramref name="world"/> through <paramref name="office"/>; hidden while the point is off the screen (an arrow at the edge would point at the plate, not the thing).</summary>
    public void PointAt(Camera office, Vector3 world, bool near = false)
    {
        float lift = near ? arrowLift * NearShare : arrowLift;
        if (arrow == null)
            return;
        arrow.gameObject.SetActive(true);
        Face(false);
        if (!OverlayProjection.TryPlace(arrow, _canvasRect, office, world, new Vector2(0f, lift + Bob())))
        {
            HideArrow();
            return;
        }
        if (!OverPlate())
            return;
        // Above the point it would sit on the plate (QA2 2026-10-16): under it, pointing up.
        Face(true);
        if (!OverlayProjection.TryPlace(arrow, _canvasRect, office, world, new Vector2(0f, -(lift + Bob()))) || OverPlate())
            HideArrow();
    }

    /// <summary>
    /// The painted desk's look (desk v3; Saleh's rule: everything diegetic,
    /// and the review of the day-1 still: the plate covered the hall and the
    /// city, the arrow floated over the desk as a blue button): the plate
    /// docks small in the top-left corner (ChromeLayout.QuietPlate), over the
    /// painted booth's dark header, clear of the view plates (the STAMPS tab
    /// on the top edge, which the top-right dock covered; the CITY tab on the
    /// left edge below it; Saleh 2026-10-28: "where is all the ui?" brought
    /// them back), covering neither the hall behind the bars nor the desk; the
    /// arrow is a small warm chevron with no plate, bobbing less. Called by the
    /// office binder when the painted desk is installed (DESK-HOMES; the owner,
    /// CONTENT, may restyle it).
    /// </summary>
    public void Quiet()
    {
        if (plate != null)
        {
            plate.anchorMin = plate.anchorMax = plate.pivot = new Vector2(0f, 1f);
            plate.anchoredPosition = new Vector2(ChromeLayout.QuietMargin, -ChromeLayout.QuietMargin);
            plate.localScale = Vector3.one * ChromeLayout.QuietPlateScale;
            plate.sizeDelta = new Vector2(ChromeLayout.GuidePlateWidth, ChromeLayout.GuidePlateTall);
        }
        if (line != null)
        {
            // The plate's line takes the largest size that fits, up to QuietLineMost canvas px (a capital about 11 px high on a 1280x1024 screen for the tutorial's lines); the builder's 22 px top and 14 px floor gave 7 px there.
            line.fontSizeMax = QuietLineMost;
            line.fontSizeMin = QuietLineLeast;
        }
        if (arrow != null)
        {
            if (arrow.TryGetComponent(out Image backing))
                backing.enabled = false;
            // The kit skins the arrow as a slate key (its face, a child image) with a cream glyph (an image too): the face goes, the glyph takes the amber.
            foreach (Image part in arrow.GetComponentsInChildren<Image>(true))
            {
                if (part.transform == arrow)
                    continue;
                if (part.name == UiKitSO.FaceName)
                    part.enabled = false;
                else
                    part.color = QuietArrowInk;
            }
            foreach (TMP_Text glyph in arrow.GetComponentsInChildren<TMP_Text>(true))
            {
                glyph.color = QuietArrowInk;
                glyph.outlineColor = QuietArrowRim;
                glyph.outlineWidth = 0.3f;
            }
            arrow.localScale = Vector3.one * QuietArrowScale;
        }
        arrowBob = Mathf.Min(arrowBob, QuietBob);
        arrowLift = QuietArrowLift;
    }

    /// <summary>
    /// Keeps the plate off <paramref name="thing"/> (the AVAILABLE sign's click box) and off <paramref name="point"/> (the world point the arrow points at): its top sits
    /// under the lower of the two footprints on the canvas when the quiet dock would cover one (ChromeLayout.PlateTop), else at the quiet margin. Either may be null.
    /// Called by the guide director every frame the plate shows.
    /// </summary>
    public void KeepClear(Camera office, Collider thing, Vector3? point = null)
    {
        if (plate == null || _canvasRect == null || office == null || _strip)
            return;
        if (plate.anchorMin != new Vector2(0f, 1f) || plate.anchorMax != new Vector2(0f, 1f))
            return; // only the quiet dock (top left) is moved
        float top = ChromeLayout.QuietMargin, height = _canvasRect.rect.height;
        if (thing != null && thing.enabled && thing.gameObject.activeInHierarchy)
        {
            if (!TryFootprint(office, thing.bounds, out ChromeLayout.Box box))
                return;
            top = Mathf.Max(top, ChromeLayout.PlateTop(box, height));
        }
        if (point is Vector3 spot && TryFootprint(office, new Bounds(spot, Vector3.one * PointSize), out ChromeLayout.Box at))
            top = Mathf.Max(top, ChromeLayout.PlateTop(at, height));
        plate.anchoredPosition = new Vector2(plate.anchoredPosition.x, -top);
    }

    /// <summary>The edge (world units) of the box a pointed-at point stands for in <see cref="KeepClear"/>.</summary>
    private const float PointSize = 0.02f;

    /// <summary>The canvas box (units from the top-left corner) that <paramref name="b"/> covers through <paramref name="office"/>; false when a corner is behind the camera.</summary>
    private bool TryFootprint(Camera office, Bounds b, out ChromeLayout.Box box)
    {
        Rect canvas = _canvasRect.rect;
        float left = float.MaxValue, right = float.MinValue, top = float.MaxValue, bottom = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
            if (!OverlayProjection.TryToCanvas(_canvasRect, office, corner, true, out Vector2 local))
            {
                box = default;
                return false;
            }
            left = Mathf.Min(left, local.x - canvas.xMin);
            right = Mathf.Max(right, local.x - canvas.xMin);
            top = Mathf.Min(top, canvas.yMax - local.y);
            bottom = Mathf.Max(bottom, canvas.yMax - local.y);
        }
        box = new ChromeLayout.Box(left, top, right, bottom);
        return true;
    }

    /// <summary>True while the plate hides because a lifted paper leaves it no room (the arrow still shows).</summary>
    public bool Dodged { get; private set; }

    private bool _strip, _wide;
    private Vector2 _lineMin, _lineMax, _buttonMin, _buttonMax;

    /// <summary>
    /// In the reading view the plate becomes a short strip in the top band (ChromeLayout.GuideStripTall), which holds no framed work and lies above a paper
    /// lifted to read (its top margin is deeper). It is as wide as the BACK plate leaves (the line then reads on one line at 22 px or more), and 720 wide while
    /// the verdict ribbon shows (the ribbon lies right of that). Only the quiet dock (top left) changes. Called by the guide director every frame.
    /// </summary>
    public void DockStrip(bool on, bool ribbon)
    {
        bool wide = on && !ribbon;
        if ((on == _strip && wide == _wide) || plate == null || _canvasRect == null || plate.anchorMin != new Vector2(0f, 1f) || plate.anchorMax != new Vector2(0f, 1f))
            return;
        RectTransform lineBox = line != null ? line.rectTransform : null, button = skipButton != null ? (RectTransform)skipButton.transform : null;
        if (on && !_strip)
        {
            if (lineBox != null) { _lineMin = lineBox.anchorMin; _lineMax = lineBox.anchorMax; }
            if (button != null) { _buttonMin = button.anchorMin; _buttonMax = button.anchorMax; }
        }
        _strip = on;
        _wide = wide;
        Dodged = false;
        float width = wide ? ChromeLayout.GuideStripWidth(_canvasRect.rect.width) : ChromeLayout.GuidePlateWidth;
        plate.localScale = Vector3.one * ChromeLayout.QuietPlateScale;
        plate.sizeDelta = new Vector2(width, on ? ChromeLayout.GuideStripTall : ChromeLayout.GuidePlateTall);
        plate.anchoredPosition = new Vector2(ChromeLayout.QuietMargin, on ? -ChromeLayout.GuideStripTop : -ChromeLayout.QuietMargin);
        if (lineBox != null)
        {
            // the line lies right of the header pill and left of the button, in pixels of the plate
            lineBox.anchorMin = on ? new Vector2(StripPillRoom / width, 0.04f) : _lineMin;
            lineBox.anchorMax = on ? new Vector2(1f - StripButtonRoom / width, 0.96f) : _lineMax;
            line.fontSizeMin = wide ? QuietLineWide : QuietLineLeast;
        }
        foreach (Button b in new[] { skipButton, okButton })
            if (b != null)
            {
                var r = (RectTransform)b.transform;
                r.anchorMin = on ? new Vector2(1f - (StripButtonRoom - 15f) / width, 0.12f) : _buttonMin;
                r.anchorMax = on ? new Vector2(1f - 12f / width, 0.88f) : _buttonMax;
            }
    }

    /// <summary>The strip's room (plate px) for the header pill at its left and for the button at its right, and the least line size in the wide strip (canvas px).</summary>
    private const float StripPillRoom = 190f, StripButtonRoom = 215f, QuietLineWide = 22f;

    /// <summary>
    /// Keeps the plate off the paper lifted to read, which fills <paramref name="paper"/> (screen pixels, y up), when <paramref name="lifted"/>: the plate moves to the
    /// paper's roomier side and shrinks to fit (ChromeLayout.PlateBesideLifted), or hides when even that leaves no room; else it returns to its quiet place.
    /// Called by the guide director every frame, before it shows the plate.
    /// </summary>
    public void KeepClearOfPaper(bool lifted, Rect paper)
    {
        if (plate == null || _canvasRect == null || _strip || plate.anchorMin != new Vector2(0f, 1f) || plate.anchorMax != new Vector2(0f, 1f))
            return; // only the quiet dock (top left) is moved; the strip lies above a lifted paper
        float canvasWidth = _canvasRect.rect.width, k = canvasWidth / Screen.width;
        (float left, float scale) = lifted ? ChromeLayout.PlateBesideLifted(canvasWidth, paper.xMin * k, paper.xMax * k) : (ChromeLayout.QuietMargin, ChromeLayout.QuietPlateScale);
        Dodged = scale <= 0f;
        if (Dodged)
        {
            plate.gameObject.SetActive(false);
            return;
        }
        plate.anchoredPosition = new Vector2(left, plate.anchoredPosition.y);
        plate.localScale = Vector3.one * scale;
    }

    /// <summary>The quiet look's line size range (canvas px).</summary>
    private const float QuietLineLeast = 16f, QuietLineMost = 26f;

    /// <summary>The quiet look's arrow scale, ink (the painting's lamp amber) and bob (the plate's scale and margin: ChromeLayout).</summary>
    private const float QuietArrowScale = 3.2f, QuietBob = 8f, QuietArrowLift = 80f;

    /// <inheritdoc cref="QuietArrowScale"/>
    private static readonly Color QuietArrowInk = new Color(0.88f, 0.14f, 0.1f, 1f);

    /// <summary>The arrow's outline: cream, so the red stands out from the brown desk and the dark switchboard.</summary>
    private static readonly Color32 QuietArrowRim = new Color32(250, 238, 205, 255);

    /// <summary>Points the arrow down at the top of the overlay control <paramref name="target"/> (up at it from under it when it lies on the screen's top edge or the arrow would cover the plate); hidden while it is hidden, or while it draws nothing.</summary>
    public void PointAt(RectTransform target)
    {
        if (arrow == null || _canvasRect == null || target == null || !target.gameObject.activeInHierarchy || (target.TryGetComponent(out Graphic drawn) && !drawn.enabled))
        {
            HideArrow();
            return;
        }
        Vector3 top = target.TransformPoint(new Vector3(target.rect.center.x, target.rect.yMax, 0f));
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, RectTransformUtility.WorldToScreenPoint(null, top), null, out Vector2 local))
        {
            HideArrow();
            return;
        }
        arrow.gameObject.SetActive(true);
        Face(false);
        Vector2 half = arrow.rect.size * 0.5f;
        float gap = arrowLift * 0.5f + half.y + Bob();
        bool room = local.y + gap + half.y <= _canvasRect.rect.yMax;
        if (room)
            Place(local + new Vector2(0f, gap), half);
        if (room && !OverPlate())
            return;
        // Above the control it would sit on the plate (the Back control under it, QA2 2026-10-16), or past the screen's top (the STAMPS tab on the top edge): under it, pointing up.
        Vector3 bottom = target.TransformPoint(new Vector3(target.rect.center.x, target.rect.yMin, 0f));
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, RectTransformUtility.WorldToScreenPoint(null, bottom), null, out Vector2 under))
        {
            HideArrow();
            return;
        }
        Face(true);
        Place(under - new Vector2(0f, gap), half);
        if (OverPlate())
            HideArrow();
    }

    /// <summary>Puts the arrow's centre at <paramref name="at"/> (canvas px from the centre), kept inside the screen.</summary>
    private void Place(Vector2 at, Vector2 half)
    {
        Rect bounds = _canvasRect.rect;
        at.x = Mathf.Clamp(at.x, bounds.xMin + half.x, bounds.xMax - half.x);
        at.y = Mathf.Clamp(at.y, bounds.yMin + half.y, bounds.yMax - half.y);
        arrow.anchoredPosition = at;
    }

    /// <summary>Turns the arrow to point down (its tip at its bottom, the default) or, when <paramref name="up"/>, up from under its target.</summary>
    private void Face(bool up) => arrow.localEulerAngles = up ? new Vector3(0f, 0f, 180f) : Vector3.zero;

    /// <summary>True when the arrow, where it sits now, overlaps the shown plate (it would cover the prompt's line).</summary>
    private bool OverPlate() => plate != null && _canvasRect != null && plate.gameObject.activeInHierarchy && CanvasRect(arrow).Overlaps(CanvasRect(plate));

    private readonly Vector3[] _corners = new Vector3[4];

    /// <summary><paramref name="rt"/>'s bounds in the canvas's local space.</summary>
    private Rect CanvasRect(RectTransform rt)
    {
        rt.GetWorldCorners(_corners);
        Vector2 a = _canvasRect.InverseTransformPoint(_corners[0]);
        Vector2 b = _canvasRect.InverseTransformPoint(_corners[2]);
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    /// <summary>The arrow's bob this frame (unscaled time: it bobs while the clock is held).</summary>
    private float Bob() => Mathf.Sin(Time.unscaledTime * 3f) * arrowBob;
}
