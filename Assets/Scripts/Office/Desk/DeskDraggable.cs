using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Drags a desk object across a DeskSurface with the EventSystem (its collider
/// proxy is found by the office camera's PhysicsRaycaster): the pointer is
/// projected onto the desk plane and the held point stays under it (a stamp:
/// its centre, kept inside the desk area; a paper or the folder: never held
/// back, desk-drag-feel R1) (Follow). The proxy is off during the drag, so
/// the release is never over the object itself (no click follows a drag) and
/// the drop is decided by the projected pointer (DragEnded). While disabled
/// by its owner the EventSystem sends it nothing, so disabling it mid-drag
/// ends the drag at once
/// (DragCancelled; audit R5-002: the drag used to stay open for good, the proxy
/// off); the moves and the release of that press are ignored if it is enabled
/// again before the button comes up. While its owner takes it out of the
/// raycast (SetRaycastable) the proxy is off too, so clicks reach what lies
/// under it. Only the left button drags (Papers, Please's one mouse button:
/// left-press and drag moves a document; a right-click backs out, and
/// mid-drag it cancels the drag: Cancel, ControlRules). Generic: the papers
/// and the rulebook use it on the desk plane, the stamps carried a height
/// above it (Init's height: Saleh 2026-10-06, "the stamp should be two stamps
/// that I physically move"). A paper keeps the offset it was grabbed at
/// (times GrabScale: a paper resized under the cursor at the counter's edge
/// keeps the held point under it); a stamp is carried by its anchor (Init's
/// anchor, its die): the anchor stays straight above the point the pointer
/// shows (Init's aim: on the paper under the pointer, not the bare desk plane
/// under it, which an oblique view sees millimetres away), wherever the stamp
/// was grabbed (Saleh 2026-10-06: "when I stamp it doesn't stamp where I'm
/// pressing"). Every drag is a hold (DOC-HANDLE, BUG-55): it Begins in the
/// desk's HoldRegistry and Ends there; the registry's Cancel cancels it
/// (CancelHold). The held object follows the pointer every frame, re-projected
/// through the moving camera during any blend (LateUpdate), not only when the
/// pointer moves; and the game losing the focus (Alt+Tab) cancels the drag
/// before the Input System's release of the button can drop it
/// (OnApplicationFocus, on the change only: a drag driven while the editor
/// runs unfocused, as the QA rig's does, is not affected), so nothing is
/// committed.
/// </summary>
public sealed class DeskDraggable : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IHoldable
{
    /// <summary>The collider the raycaster finds (off while dragged, and while out of the raycast).</summary>
    [SerializeField] private Collider proxy;

    private DeskSurface _surface;
    private float _height;
    private Transform _anchor;
    private Func<Ray, Vector3?> _aim;
    private Vector3 _grabOffset;
    private bool _dragging;
    private bool _raycastable = true;

    /// <summary>How high over the desk plane the point the press met lies (metres; 0 for a press on the desk plane or a drag by its anchor): the pointer is followed on the plane at that height, so that point, not the desk plane under it, stays under the pointer.</summary>
    private float _grabHeight;

    /// <summary>The highest grab height taken (metres): a press hit higher than this (no desk thing is) falls back to the desk plane.</summary>
    private const float MaxGrabHeight = 0.12f;

    /// <summary>A rectangle no carry reaches: Clamp with it only puts a point on the desk plane.</summary>
    private static readonly DeskRect Unbounded = new DeskRect(0f, 0f, 1e6f, 1e6f);

    /// <summary>The camera and the screen point of the drag's last pointer move: the drag re-projects them every frame.</summary>
    private Camera _camera;
    private Vector2 _pointer;

    /// <summary>The camera's pose and the grab scale at the last follow: a frame with neither changed (nor the pointer) needs no new follow.</summary>
    private Vector3 _followedFrom;
    private Quaternion _followedTurn;
    private float _followedScale = 1f;
    private bool _moved;

    /// <summary>Raised when a drag starts.</summary>
    public event Action<DeskDraggable> DragBegan;

    /// <summary>Raised when a drag ends, with the pointer projected onto the desk (or the object's position when the projection fails).</summary>
    public event Action<DeskDraggable, Vector3> DragEnded;

    /// <summary>Raised when a drag is cut short: the object was disabled mid-drag (its owner took its input away, or it is being destroyed), the drag was cancelled (a right-click, Esc or a view key: the hold registry), or the game lost the focus, so no drop will come.</summary>
    public event Action<DeskDraggable> DragCancelled;

    /// <summary>Raised as the object follows the pointer, with the pointer projected onto the desk (the desk sizes a document by the zone it is over).</summary>
    public event Action<DeskDraggable, Vector3> Dragged;

    /// <summary>True while a drag runs.</summary>
    public bool IsDragging => _dragging;

    /// <summary>Where the object was when the last drag started, or when RememberPosition last took note.</summary>
    public Vector3 PickUpPosition { get; private set; }

    /// <summary>How much the grab offset is scaled now (1 at the grab): its owner sets it while the held thing changes size under the cursor (a paper crossing the counter's edge), so the held point stays under the cursor.</summary>
    public float GrabScale { get; set; } = 1f;

    /// <summary>The held object's origin from the pointer's point now (world, along the desk plane; the grab offset times GrabScale): the held point is the origin minus this.</summary>
    public Vector3 GrabOffset => _grabOffset * GrabScale;

    /// <summary>How high over the desk plane the point the press met lies (metres; 0 for a press on the desk plane or a drag by its anchor): the pointer's point is taken on the plane at this height (FOLD-01 round 3).</summary>
    public float GrabHeight => _grabHeight;

    /// <summary>The camera the drag is seen through (the press's; null before a drag).</summary>
    public Camera DragCamera => _camera;

    /// <summary>Where a point the press met on the drawn object lies at rest (its owner's: a paper lifted to read, DeskDocument), so a drag holds it as at rest; null: the point as met.</summary>
    public Func<Vector3, Vector3> PressAtRest { get; set; }

    /// <summary>
    /// Where a root the last follow placed lies once the grab scale is
    /// <paramref name="scale"/>: the held point stays where that follow put
    /// it, and the grab offset grows (or shrinks) round it. FOLD-01 round 4:
    /// the root a paper still growing at the counter's edge will reach once its
    /// size ends its ease, where its bound and its drop judge it (G2, G4), and
    /// the root of a paper let go while its size still eases (G4: it grows
    /// round the held point, not its root).
    /// </summary>
    public Vector3 Regrown(Vector3 root, float scale) => root + _grabOffset * (scale - _followedScale);

    /// <summary>
    /// Where its owner keeps the held object's origin, or null: given the
    /// origin the pointer asks for, the origin it takes (the stamps: risen over
    /// the rack). Papers and the folder have none since desk-drag-feel (R1: a
    /// bound that held them on the desk was an invisible wall).
    /// </summary>
    public Func<Vector3, Vector3> Bound { get; set; }

    /// <summary>Takes note of where the object lies now as its pick-up point: the scanner feeding itself a paper (the Auto-Feed Scanner) sends it back here after the scan, as a dragged paper goes back to where it was picked up.</summary>
    public void RememberPosition() => PickUpPosition = transform.position;

    /// <summary>Sets the desk this object moves on, how far above its plane the object's origin is carried (<paramref name="height"/>, metres: 0 for a paper or the rulebook, which lie on it; a stamp's foot hangs over the papers), the point carried straight above the pointer (<paramref name="anchor"/>: a stamp's die; null keeps the grab offset, as a paper does), and where the pointer's ray points (<paramref name="aim"/>: the stamps' paper under the pointer; null or no answer: the desk plane).</summary>
    public void Init(DeskSurface surface, float height = 0f, Transform anchor = null, Func<Ray, Vector3?> aim = null)
    {
        _surface = surface;
        _height = height;
        _anchor = anchor;
        _aim = aim;
    }

    /// <summary>
    /// Puts the object in the raycast or takes it out (DeskDocument: a paper
    /// the office has put away, so a click on it reaches what lies under it).
    /// The proxy stays off during a drag either way, and follows this when the
    /// drag ends.
    /// </summary>
    public void SetRaycastable(bool raycastable)
    {
        _raycastable = raycastable;
        if (proxy != null && !_dragging)
            proxy.enabled = raycastable;
    }

    /// <summary>
    /// Records the pick-up position and the grab offset (with an anchor, the
    /// offset from the anchor to the object's origin: the anchor goes over the
    /// pointer), turns the proxy off and holds it in the desk's hold registry
    /// (the left button only; another hold is let go first). The grab offset
    /// is taken from the point the press met on the object itself (PressPoint),
    /// not where the drag begins: the EventSystem begins a drag only once the
    /// pointer has moved past its drag threshold, and an offset taken there
    /// kept the held point that far from the pointer for the whole drag
    /// (FOLD-01 round 3: in the office view about 9 cm on the desk at the
    /// counter, and GrabScale grows it with a paper's size, so a passport
    /// pulled from the counter hung 19 cm past the pointer). Papers, Please:
    /// the point pressed stays under the pointer. The pointer is then followed
    /// on the plane at that point's height (GrabHeight), so the point pressed,
    /// lying as high as it lay when pressed, comes to rest under the pointer.
    /// </summary>
    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
            return;
        _dragging = true;
        PickUpPosition = transform.position;
        _grabOffset = Vector3.zero;
        _grabHeight = 0f;
        GrabScale = 1f;
        _carryTurn = transform.rotation;
        _tilted = false;
        _camera = eventData.pressEventCamera;
        _pointer = eventData.position;
        if (_surface != null && _anchor != null)
            _grabOffset = Vector3.ProjectOnPlane(transform.position - _anchor.position, _surface.transform.up);
        else if (_surface != null && PressPoint(eventData, out Vector3 point))
        {
            _grabOffset = Vector3.ProjectOnPlane(transform.position - point, _surface.transform.up);
            float height = Vector3.Dot(point - _surface.transform.position, _surface.transform.up);
            _grabHeight = height > 0f && height <= MaxGrabHeight ? height : 0f;
        }
        if (proxy != null)
            proxy.enabled = false;
        HoldRegistry.Desk.Begin(this);
        DragBegan?.Invoke(this);
    }

    /// <summary>
    /// The point the press met on the object (the raycaster's hit on its
    /// click box: the paper's sheet as it is drawn), else where the press
    /// meets the desk plane. The desk plane alone was wrong at the counter:
    /// in the office view the counter is seen at a grazing angle, so a sheet a
    /// few millimetres high is met 3.4 cm in front of where the press's ray
    /// meets the desk plane, and GrabScale grew that to 11.5 cm at the desk
    /// size: a passport pressed at its middle came to rest with the pointer
    /// near its top edge (FOLD-01 round 3, counter_drag).
    /// </summary>
    private bool PressPoint(PointerEventData eventData, out Vector3 point)
    {
        RaycastResult hit = eventData.pointerPressRaycast;
        if (hit.isValid && hit.gameObject != null && hit.gameObject.transform.IsChildOf(transform) && hit.worldPosition != Vector3.zero)
        {
            point = PressAtRest != null ? PressAtRest(hit.worldPosition) : hit.worldPosition;
            return true;
        }
        return _surface.TryProject(eventData.pressEventCamera, eventData.pressPosition, out point);
    }

    /// <summary>
    /// Where the pointer's ray meets the plane at the grab height (the height
    /// of the point the press met), given where it meets the desk plane
    /// (<paramref name="onDesk"/>, returned without a grab height). In the
    /// office view a paper a few millimetres high, followed on the desk plane,
    /// came to rest 2 cm past the pointer (FOLD-01 round 3).
    /// </summary>
    private Vector3 AtGrabHeight(Vector3 onDesk)
    {
        if (_grabHeight <= 0f || _camera == null)
            return onDesk;
        Ray ray = _camera.ScreenPointToRay(_pointer);
        Vector3 up = _surface.transform.up;
        var plane = new Plane(up, _surface.transform.position + up * _grabHeight);
        return plane.Raycast(ray, out float enter) ? ray.GetPoint(enter) : onDesk;
    }

    /// <summary>Takes the pointer's new place and follows it (nothing once the drag was cut short).</summary>
    public void OnDrag(PointerEventData eventData)
    {
        if (!_dragging)
            return;
        _camera = eventData.pressEventCamera;
        _pointer = eventData.position;
        _moved = true;
        Follow();
    }

    /// <summary>While dragged, follows the pointer again whenever the camera moved (a blend, a tilt) or the grab scale changed since the last follow: the held thing stays glued to the cursor every frame (BUG-55).</summary>
    private void LateUpdate()
    {
        if (!_dragging || _camera == null)
            return;
        Transform eye = _camera.transform;
        if (_moved || eye.position != _followedFrom || eye.rotation != _followedTurn || !Mathf.Approximately(GrabScale, _followedScale))
            Follow();
    }

    /// <summary>
    /// The object goes where the pointer shows through the camera now, carried
    /// at its height above the desk; Dragged says where the pointer is on the
    /// desk. A paper or the folder: the pressed point stays under the pointer
    /// wherever it goes, on the desk plane; nothing holds it back (desk-drag-feel
    /// R1, Saleh 2026-12-02: "invisible walls"); the release decides where it
    /// lies. The owner's Bound, if any, still applies (the stamps' rise over
    /// the rack). A stamp, carried by its anchor, keeps its origin clamped to
    /// the clamp area (its carry is DeskStamps').
    /// </summary>
    private void Follow()
    {
        _moved = false;
        if (_camera != null)
        {
            _followedFrom = _camera.transform.position;
            _followedTurn = _camera.transform.rotation;
        }
        _followedScale = GrabScale;
        if (_surface == null || _camera == null)
            return;
        bool onPlane = _surface.TryProject(_camera, _pointer, out Vector3 point);
        Vector3 at;
        if (_anchor == null && Raised(onPlane, point, out Vector3 raised, out Quaternion tilt))
        {
            // held-in-view (2026-12-04): where the eye would see the desk plane at a grazing angle the held point leaves the plane and stays on the pointer's ray, the paper tilted toward the eye (Raised), so it stays drawn under the pointer instead of shrinking away (the office view's ray met the plane up to 448 m away, or not at all above the horizon).
            if (!onPlane)
                point = raised;
            _raisedHeld = raised;
            _tilted = true;
            transform.rotation = tilt * _carryTurn;
            at = raised + tilt * GrabOffset;
        }
        else if (!onPlane)
            return;
        else
        {
            Untilt();
            Vector3 held = Aimed(AtGrabHeight(point));
            // A paper or the folder is never clamped while carried (desk-drag-feel R1, Saleh 2026-12-02: "invisible walls"): the held point stays under the pointer, the release decides where it lies. Only a stamp, carried by its anchor, keeps the clamp.
            at = _anchor != null ? _surface.Clamp(held + GrabOffset) : _surface.Clamp(held, Unbounded) + GrabOffset;
        }
        if (Bound != null)
            at = Bound(at);
        transform.position = at + _surface.transform.up * _height;
        Dragged?.Invoke(this, point);
    }

    /// <summary>The lowest angle (degrees) the eye sees a carried paper at: the office view sees the desk area's far edge at about 17 degrees, the desk view sees the desk at 45 or more.</summary>
    private const float MinView = 16f;

    /// <summary>How fast a raised paper turns toward the eye past the threshold: 1.5 turns it to MinView and half as much again, so it opens up (seen at 24 degrees at the horizon) instead of holding the far edge's grazing look (held-in-view run 2: x0.13 at the horizon with 1; run 4: the folder x3.4 at the top left with 2).</summary>
    private const float TiltGain = 1.5f;

    /// <summary>The rotation at the drag's start, the held point last raised, and whether the paper is tilted now (Raised).</summary>
    private Quaternion _carryTurn = Quaternion.identity;
    private Vector3 _raisedHeld;
    private bool _tilted;

    /// <summary>
    /// True when the eye would see the desk plane where the pointer's ray meets
    /// it at less than MinView, or the ray misses it (above the horizon):
    /// <paramref name="raised"/> is then the ray's point at the distance where
    /// the plane is seen at MinView (so the carry is continuous there), and
    /// <paramref name="tilt"/> turns the paper about that point toward the eye
    /// by TiltGain times what the eye's view falls short of MinView (none at
    /// the threshold, so the turn is continuous).
    /// </summary>
    private bool Raised(bool onPlane, Vector3 point, out Vector3 raised, out Quaternion tilt)
    {
        Ray ray = _camera.ScreenPointToRay(_pointer);
        Vector3 up = _surface.transform.up;
        float eyeHeight = Vector3.Dot(ray.origin - _surface.transform.position, up);
        raised = default;
        tilt = Quaternion.identity;
        if (eyeHeight <= 0f)
            return false;
        float reach = eyeHeight / Mathf.Sin(MinView * Mathf.Deg2Rad);
        if (onPlane && Vector3.Distance(ray.origin, point) <= reach)
            return false;
        raised = ray.GetPoint(Mathf.Min(reach, BeforeBooth(ray, up)));
        Vector3 toEye = (ray.origin - raised).normalized;
        float seen = Mathf.Asin(Mathf.Clamp(Vector3.Dot(toEye, up), -1f, 1f)) * Mathf.Rad2Deg;
        Vector3 axis = Vector3.Cross(up, Vector3.ProjectOnPlane(toEye, up));
        if (seen < MinView && axis.sqrMagnitude > 1e-8f)
            tilt = Quaternion.AngleAxis(TiltGain * (MinView - seen), axis.normalized);
        return true;
    }

    /// <summary>How far (metres, along the desk) in front of the booth's front a raised held point stays: more than half a paper or the shut folder, so none of it reaches behind the window frame.</summary>
    private const float BoothMargin = 0.3f;

    /// <summary>
    /// The distance along <paramref name="ray"/> at which it comes BoothMargin
    /// short of the booth's front (DeskSurface.BoothFront: its nearest corner,
    /// measured along the desk away from the eye), so a raised paper is drawn
    /// in front of the window frame and the bars (held-in-view run 2: at the
    /// screen's top the paper hung behind the lintel); infinity without a booth.
    /// </summary>
    private float BeforeBooth(Ray ray, Vector3 up)
    {
        if (!(_surface.BoothFront is Bounds front))
            return float.PositiveInfinity;
        Vector3 away = Vector3.ProjectOnPlane(_camera.transform.forward + _camera.transform.up, up).normalized;
        float along = Vector3.Dot(ray.direction, away);
        if (along < 1e-3f)
            return float.PositiveInfinity;
        float depth = float.MaxValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 c = new Vector3((i & 1) == 0 ? front.min.x : front.max.x, (i & 2) == 0 ? front.min.y : front.max.y, (i & 4) == 0 ? front.min.z : front.max.z);
            depth = Mathf.Min(depth, Vector3.Dot(c - ray.origin, away));
        }
        return Mathf.Max(0.05f, (depth - BoothMargin) / along);
    }

    /// <summary>A tilted paper back to its rotation at the drag's start, about its raised held point (Raised).</summary>
    private void Untilt()
    {
        if (!_tilted)
            return;
        _tilted = false;
        transform.SetPositionAndRotation(_raisedHeld + GrabOffset + _surface.transform.up * _height, _carryTurn);
    }

    /// <summary>Turns the proxy back on (unless the object is out of the raycast), lets go of the hold and reports where the pointer was released (nothing once the drag was cut short: a cancel, the focus lost).</summary>
    public void OnEndDrag(PointerEventData eventData)
    {
        if (!_dragging)
            return;
        _dragging = false;
        HoldRegistry.Desk.End(this);
        if (proxy != null)
            proxy.enabled = _raycastable;
        Untilt();
        Vector3 released = transform.position;
        if (_surface != null && _surface.TryProject(eventData.pressEventCamera, eventData.position, out Vector3 point))
            released = point;
        DragEnded?.Invoke(this, released);
    }

    /// <summary>Where the pointer points for the object's place: Init's aim along the pointer's ray when it answers, else <paramref name="onPlane"/> (the pointer on the desk plane).</summary>
    private Vector3 Aimed(Vector3 onPlane)
    {
        Vector3? aimed = _aim != null && _camera != null ? _aim(_camera.ScreenPointToRay(_pointer)) : null;
        return aimed ?? onPlane;
    }

    /// <summary>Cancels a running drag (a right-click, Esc or a view key backs out of it, ControlRules.BackOut): the moves and the release of this press are ignored, the proxy follows the raycast again and DragCancelled says so (the owner puts the object back where it was picked up).</summary>
    public void Cancel() => OnDisable();

    /// <summary>The hold registry lets go of this drag (another hold began, a back-out, a view key, the focus lost): the drag is cancelled.</summary>
    public void CancelHold() => Cancel();

    /// <summary>The game lost the focus (Alt+Tab): a running drag is cancelled at once, so the release the Input System sends for the button on focus loss is ignored (BUG-55: it used to drop the paper on the counter or stamp with the held dater).</summary>
    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
            Cancel();
    }

    /// <summary>A drag cut short: disabled (or cancelled), the object gets no release from the EventSystem, so the drag ends here, the hold is let go, the proxy follows the raycast again and DragCancelled says so.</summary>
    private void OnDisable()
    {
        if (!_dragging)
            return;
        _dragging = false;
        HoldRegistry.Desk.End(this);
        if (proxy != null)
            proxy.enabled = _raycastable;
        Untilt();
        DragCancelled?.Invoke(this);
    }
}
