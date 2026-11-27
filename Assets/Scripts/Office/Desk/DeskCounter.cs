using TMPro;
using UnityEngine;

/// <summary>
/// The counter (Papers, Please's, Saleh 2026-10-06: "the counter
/// (traveller's side) shows documents small; the desk shows them full size;
/// dragging a document back onto the counter hands it back"; then "this top
/// line is super annoying, it keeps shrinking the documents as I try to
/// stamp ... reduce the size of the top counter line"): a slim strip of the
/// desk's clamp area at its far edge along the office view
/// (DeskConfigSO.counterDepth deep), ending where the reading view shows the
/// desk at ViewTop of the screen's height, so it is always reachable while
/// reading. Papers handed over land small in a row along it
/// (Spot, DeskConfigSO.counterSpotInset from its far edge); a paper dropped
/// with the pointer on it (Contains) hands the papers back once the passport
/// carries its verdict and bounces back to the desk before that
/// (DeskPapers.Drop). It is drawn as an ivory see-through strip with its name
/// ("COUNTER"), with "▲ HAND BACK ▲", brighter, once the passport carries its
/// verdict, and lit while a dragged paper's pointer is over it (Show's
/// hover: the only cue, a dragged paper keeps its size there) with "STAMP
/// THE PASSPORT FIRST" before the verdict. The office binder binds it once
/// the desk and the reading view are placed; Build Office UI builds its
/// strip and label. The geometry is DeskZones'.
/// </summary>
public sealed class DeskCounter : MonoBehaviour
{
    /// <summary>The desk tuning (the counter's depth, spots and spacing).</summary>
    [SerializeField] private DeskConfigSO config;

    /// <summary>The desk plane (its clamp area's far edge is the counter's).</summary>
    [SerializeField] private DeskSurface surface;

    /// <summary>The reading view (optional): the counter ends where it shows the desk at ViewTop of the screen.</summary>
    [SerializeField] private DeskView deskView;

    /// <summary>The strip's root (shown while a traveller is at the desk).</summary>
    [SerializeField] private GameObject zone;

    /// <summary>The strip's quad (sized at Bind to the counter: as wide as the desk allows either side of the view's centre line, counterDepth deep).</summary>
    [SerializeField] private Renderer strip;

    /// <summary>The strip's label: the counter's name, "▲ HAND BACK ▲" once the passport carries its verdict, or "STAMP THE PASSPORT FIRST" while a paper is dragged over it before that.</summary>
    [SerializeField] private TMP_Text label;

    /// <summary>The strip's tint while it is only the counter, and while the stamped passport can be handed back there.</summary>
    [SerializeField] private Color plainTint = new Color(1f, 0.96f, 0.84f, 0.14f), handBackTint = new Color(1f, 0.96f, 0.84f, 0.34f);

    /// <summary>The strip's tint while a dragged paper's pointer is over it: with the verdict (a drop hands the papers back), and before it (a drop bounces back).</summary>
    [SerializeField] private Color hoverHandBackTint = new Color(1f, 0.96f, 0.84f, 0.6f), hoverRefusedTint = new Color(0.95f, 0.55f, 0.45f, 0.45f);

    /// <summary>How far above the desk the strip lies (metres), over the desk's own top and under the papers.</summary>
    private const float ZoneLift = 0.0004f;

    /// <summary>The highest the counter reaches on the screen in the reading view (a share of its height from the bottom): under the overlay's top controls.</summary>
    private const float ViewTop = 0.9f;

    /// <summary>How far from the counter's ends the spots keep a paper's centre (metres).</summary>
    private const float EndMargin = 0.08f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private Vector3 _forward = Vector3.forward;
    private Vector3 _right = Vector3.right;
    private MaterialPropertyBlock _block;
    private bool _handBack;
    private bool _hover;
    private bool _held;
    private float _fade;
    private TMP_Text _twin;

    /// <summary>How long the mark takes to fade in or out (seconds).</summary>
    private const float FadeSeconds = 0.18f;

    /// <summary>The mark's size as a share of the strip's depth (the label's box); it lies against the strip's near edge, where the painted counter bar over the strip's far part does not cover it.</summary>
    private const float MarkShare = 0.65f;

    /// <summary>How far each of the mark's two prints lies from the strip's middle (metres): a held paper covers one at most, so the other still names the strip.</summary>
    private const float MarkOffset = 0.33f;

    /// <summary>The strip papers are handed back on, where Bind lays it (the guide's "counter" arrow points here; this object itself stays where the builder put it).</summary>
    public Transform Strip => zone != null ? zone.transform : transform;

    /// <summary>Lays the counter along the office view's level <paramref name="levelForward"/> (the office binder, once the desk and the reading view are placed).</summary>
    public void Bind(Vector3 levelForward)
    {
        Vector3 forward = Vector3.ProjectOnPlane(levelForward, Vector3.up);
        if (forward.sqrMagnitude < 1e-6f)
            forward = Vector3.forward;
        _forward = forward.normalized;
        _right = Vector3.Cross(Vector3.up, _forward);
        if (zone == null || !Edges(out float far, out float left, out float right, out float middle))
            return;
        float depth = config.counterDepth;
        Vector3 centre = surface.transform.position + _right * middle + _forward * (far - depth / 2f) + Vector3.up * ZoneLift;
        zone.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(_forward, Vector3.up));
        if (strip != null)
            strip.transform.localScale = new Vector3(2f * Mathf.Min(middle - left, right - middle), depth, 1f);
        if (label != null)
        {
            _twin ??= Instantiate(label, label.transform.parent);
            _twin.name = "LabelTwin";
            foreach ((TMP_Text print, float side) in new[] { (label, -1f), (_twin, 1f) })
            {
                ((RectTransform)print.transform).sizeDelta = new Vector2(0.5f, depth * MarkShare);
                print.transform.localPosition = new Vector3(side * MarkOffset, label.transform.localPosition.y, (MarkShare - 1f) * depth / 2f);
            }
        }
    }

    /// <summary>True when <paramref name="point"/> (on the desk) lies on the counter (DeskZones.OnCounter); false without a desk.</summary>
    public bool Contains(Vector3 point) =>
        Edges(out float far, out _, out _, out _) && DeskZones.OnCounter(Vector3.Dot(point - surface.transform.position, _forward), far, config.counterDepth);

    /// <summary>The counter's near edge (metres from the desk's centre along the office view's level forward: everything at or beyond it is the counter, DeskZones.OnCounter); false without a desk. A desk paper refused there rests just nearer than it (DropResolver).</summary>
    public bool TryNearEdge(out float near)
    {
        near = 0f;
        if (!Edges(out float far, out _, out _, out _))
            return false;
        near = far - config.counterDepth;
        return true;
    }

    /// <summary>Where paper <paramref name="k"/> of the counter's spots lands, on the desk plane (DeskZones.CounterSpot: a row along the counter, counterSpotInset from its far edge, round the view's centre line); the desk's centre without a desk.</summary>
    public Vector3 Spot(int k)
    {
        if (!Edges(out float far, out float left, out float right, out float middle))
            return surface != null ? surface.transform.position : transform.position;
        (float x, float y) = DeskZones.CounterSpot(k, config.counterSpots, middle, left + EndMargin, right - EndMargin, far, config.counterSpotInset, config.counterSpacing, config.counterRowDepth);
        return surface.transform.position + _right * x + _forward * y;
    }

    /// <summary>Prints the strip's words again in the labels' new language (CultureThemeService.LabelsChanged).</summary>
    private void Reprint()
    {
        if (label == null)
            return;
        label.text = string.Empty;
        if (_twin != null)
            _twin.text = string.Empty;
        Show(zone == null || zone.activeSelf, _handBack, _hover);
    }

    /// <summary>Prints the strip's words in the reading language as the scene starts (the builder's are English).</summary>
    private void Start() => Reprint();

    /// <summary>Follows a change of the labels' language.</summary>
    private void OnEnable() => CultureThemeService.LabelsChanged += Reprint;

    /// <summary>Stops following it.</summary>
    private void OnDisable() => CultureThemeService.LabelsChanged -= Reprint;

    /// <summary>
    /// Hides the strip's quad, or shows it (the office binder: hidden on the painted desk; DESK-04, D57). The quad lies under
    /// the painted counter strip but in front of its bevel's foot: the painted strip covers it and its hand-back cue in the
    /// office pose, and in the reading pose it drew a slate-blue hairline along the paper slot (and a blue block over the gap
    /// strip at its right end). So it is hidden in both poses, and nothing fades with the Tab tilt (Saleh's playtest of
    /// 2026-11-07, item 13: "things are consistent as you move from one screen to the next"). The zone, its spots and the
    /// drops do not read the quad.
    /// </summary>
    public void HideStrip(bool hidden)
    {
        if (strip != null)
            strip.enabled = !hidden;
    }

    /// <summary>Shows the strip (<paramref name="shown"/>: a traveller is at the desk) with the counter's name, or "▲ HAND BACK ▲" brighter (<paramref name="handBack"/>: the passport carries its verdict); lit while a dragged paper's pointer is over it (<paramref name="hover"/>), reading "STAMP THE PASSPORT FIRST" before the verdict.</summary>
    public void Show(bool shown, bool handBack, bool hover = false, bool held = false)
    {
        if (zone != null && zone.activeSelf != shown)
            zone.SetActive(shown);
        _held = held;
        if (handBack == _handBack && hover == _hover && label != null && !string.IsNullOrEmpty(label.text))
            return;
        _handBack = handBack;
        _hover = hover;
        if (label != null)
        {
            label.text = UiText.Get(handBack ? "stamp.zone.handBack" : hover ? "stamp.zone.stampFirst" : "desk.counter");
            if (_twin != null)
                _twin.text = label.text;
        }
        Tint();
    }

    /// <summary>
    /// The mark names the counter only when it helps (counter-strip-9cm): "HAND BACK" while a paper is held and the passport
    /// carries its verdict, "STAMP THE PASSPORT FIRST" while one is held over it before. It fades in and out with easing.
    /// </summary>
    private void Update()
    {
        if (label == null)
            return;
        float target = (_held && _handBack) || (_hover && !_handBack) ? 1f : 0f;
        _fade = UiMotion.Amount.Still ? target : Mathf.MoveTowards(_fade, target, UiMotion.Delta(Time.unscaledDeltaTime) / FadeSeconds);
        label.alpha = DeskZones.Ease(_fade);
        if (_twin != null)
            _twin.alpha = label.alpha;
    }

    /// <summary>The strip's tint for its state (Show).</summary>
    private void Tint()
    {
        if (strip == null)
            return;
        Color tint = _hover ? (_handBack ? hoverHandBackTint : hoverRefusedTint) : _handBack ? handBackTint : plainTint;
        _block ??= new MaterialPropertyBlock();
        strip.GetPropertyBlock(_block);
        _block.SetColor(BaseColorId, tint);
        strip.SetPropertyBlock(_block);
    }

    /// <summary>The counter's far edge along the office view (the desk's clamp area's far edge, or nearer: as far as the reading view shows, ViewTop), the desk's left and right ends and the counter's middle across (the reading view's centre line, else the desk's), in metres from the desk's centre; false without a desk.</summary>
    private bool Edges(out float far, out float left, out float right, out float middle)
    {
        far = right = float.MinValue;
        left = float.MaxValue;
        middle = 0f;
        if (surface == null || config == null)
            return false;
        Vector3 origin = surface.transform.position;
        foreach (Vector3 corner in surface.Corners())
        {
            far = Mathf.Max(far, Vector3.Dot(corner - origin, _forward));
            left = Mathf.Min(left, Vector3.Dot(corner - origin, _right));
            right = Mathf.Max(right, Vector3.Dot(corner - origin, _right));
        }
        middle = (left + right) / 2f;
        if (deskView != null && deskView.TryViewPoint(new Vector2(0.5f, ViewTop), origin.y, out Vector3 shown))
        {
            far = Mathf.Min(far, Vector3.Dot(shown - origin, _forward));
            middle = Mathf.Clamp(Vector3.Dot(shown - origin, _right), left, right);
        }
        return true;
    }
}
