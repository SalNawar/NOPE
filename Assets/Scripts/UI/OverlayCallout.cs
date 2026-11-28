using TMPro;
using UnityEngine;

/// <summary>
/// A timed label on the office overlay canvas that takes no clicks, projected
/// at a followed transform plus an offset (OverlayProjection): the traveller's
/// speech bubble (TravellerWheel, which times each line itself and types it
/// out and flips a translated one through its Label's TextFlip) and the
/// desk props' tooltips (DeskReaction). The host stays active; its Panel child
/// is shown and hidden. It hides when its time is up, when the followed object
/// is destroyed, or when that object leaves the view (unless it keeps on
/// screen, as the speech bubble does: it then waits at the screen's edge,
/// below the office case HUD's strips). Callers apply DisplayText.
/// </summary>
public sealed class OverlayCallout : MonoBehaviour
{
    /// <summary>The shown box (anchors and pivot (0.5, 0.5) under this full-screen host; raycast targets off).</summary>
    [SerializeField] private RectTransform panel;

    /// <summary>The box's text.</summary>
    [SerializeField] private TMP_Text label;

    /// <summary>True when the box stays at the screen's edge while its object is out of view (the speech bubble, kept on screen as the camera moves; OfficeCallouts hides it while the reading view or the city shows); false hides it (the tooltips).</summary>
    [SerializeField] private bool keepOnScreen;

    /// <summary>The band at the overlay's top the box never covers (canvas reference px): the office case HUD's strips for the speech bubble; 0 for the tooltips.</summary>
    [SerializeField] private float topInset;

    /// <summary>True when the box grows with its lines (a content size fitter on the panel: the departure board's tooltip), so its size is laid out before it is placed.</summary>
    [SerializeField] private bool grows;

    private Camera _camera;
    private RectTransform _canvasRect;

    /// <summary>The callout's text, for a caller that animates it (the wheel's translation flip).</summary>
    public TMP_Text Label => label;

    /// <summary>The shown box (the speech bubble's owner places it and turns its tail).</summary>
    public RectTransform Panel => panel;

    /// <summary>The band at the overlay's top the box never covers (canvas reference px).</summary>
    public float TopInset => topInset;

    /// <summary>The overlay canvas's rect (resolved at Awake).</summary>
    public RectTransform CanvasRect => _canvasRect;

    /// <summary>The office camera the box is placed through.</summary>
    public Camera Camera => _camera;

    /// <summary>True while the box's owner places it every frame (the speech bubble: TravellerWheel, BubbleLayout) instead of the projection plus the offset; it still hides when its time is up or its object goes.</summary>
    public bool PlacedByOwner { get; set; }

    /// <summary>How the box comes in when it shows from hidden: Pop (the tooltips' slight overshoot, the default) or Fade (the speech bubble: its border, tail and lines keep their rects while it reveals, D26).</summary>
    public AppearStyle Appear { get; set; } = AppearStyle.Pop;
    private Transform _follow;
    private Vector2 _offset;
    private float _remaining;

    /// <summary>Resolves the overlay canvas once, and hides the box (never this host). The office camera comes from the office binder (SetCamera).</summary>
    private void Awake()
    {
        _canvasRect = OverlayProjection.CanvasRectOf(this);
        Hide();
    }

    /// <summary>The office camera the box is placed through (the office binder's, from the art office).</summary>
    public void SetCamera(Camera office) => _camera = office;

    /// <summary>
    /// Shows all of <paramref name="text"/> (as given) over <paramref name="follow"/>
    /// plus <paramref name="offset"/> for <paramref name="seconds"/> (infinity:
    /// until hidden), restarting the timer; a blank text or a null follow hides it.
    /// </summary>
    public void Show(string text, Transform follow, Vector2 offset, float seconds)
    {
        if (string.IsNullOrWhiteSpace(text) || follow == null || panel == null)
        {
            Hide();
            return;
        }

        if (label != null)
        {
            label.text = text;
            label.maxVisibleCharacters = text.Length;
        }
        _follow = follow;
        _offset = offset;
        _remaining = seconds;
        bool popping = !panel.gameObject.activeSelf || UiAppear.IsClosing(panel.gameObject); // a box still fading out comes back in
        panel.gameObject.SetActive(true);
        if (popping)
            UiAppear.Of(panel.gameObject, Appear).Open(); // a tooltip pops in with a slight overshoot (the game feel); the speech bubble fades in place
        if (grows)
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
        if (!PlacedByOwner && !OverlayProjection.TryPlace(panel, _canvasRect, _camera, follow.position, offset, keepOnScreen, topInset))
            Hide();
    }

    /// <summary>Hides the box with the fade style's close motion (a fading speech bubble leaves in place); any other style hides at once.</summary>
    public void Fade()
    {
        if (panel != null && panel.gameObject.activeSelf && Appear == AppearStyle.Fade)
            UiAppear.Of(panel.gameObject, Appear).Close();
        else
            Hide();
    }

    /// <summary>Hides the box.</summary>
    public void Hide()
    {
        _follow = null;
        if (panel != null)
            panel.gameObject.SetActive(false);
    }

    /// <summary>Only while shown: counts down and follows the object.</summary>
    private void LateUpdate()
    {
        if (panel == null || !panel.gameObject.activeSelf)
            return;

        _remaining -= Time.deltaTime;
        if (_remaining <= 0f || _follow == null || (!PlacedByOwner && !OverlayProjection.TryPlace(panel, _canvasRect, _camera, _follow.position, _offset, keepOnScreen, topInset)))
            Hide();
    }
}
