using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The reading view (piece 10 section 11, T1-T4; Papers, Please's desk;
/// Saleh 2026-10-20, D1: "we are doing the camera tilt no need to enlarge the
/// documents when you click them"): a document dropped on the desk tilts the
/// camera forward over it (TiltIn: DeskController), into one fixed reading
/// pose per aspect, never re-aimed per paper; a click on the mat tilts it in
/// and back; the "▲ Back" control at the top of the office overlay (shown
/// while tilted, fading in over the last third of the move: BUG-32b) and the
/// mouse wheel rolled up return, and the wheel rolled down over the empty mat
/// tilts in; a right-click and Esc return as the last thing they back out of
/// (ControlRules.BackOut, OfficeControls). BoothCoordinator returns it when
/// the next traveller is called, a newsletter shows, or the PC frame opens,
/// and says when the mat, the Back control and the wheel are live
/// (BoothRules). Nothing changes the view while the player holds something
/// (HoldRegistry.Desk; BUG-55c), and the Back control hides while they do
/// (BUG-59).
/// <para>
/// The view is a gameplay-owned Cinemachine camera, posed at bind
/// (OfficeSceneBinder) and again whenever the screen's aspect changes: on
/// the desk home map in use (the painted desk's measured map while it shows,
/// else the plan's: DeskLayoutSettings.Homes), LensFit.Reading backs it out at DeskConfigSO.deskView's
/// pitch and lens until the big mat, the stamp rack and the intercom whole,
/// the inner strips of the other homes beside it and the deal tray's strip
/// nearest it fit inside the screen's margins, under the overlay's top band
/// of chrome, and under the desk is never shown (BUG-41, 1b, 7b; Saleh's
/// "keep a big mat size": papers show at about 48% of the old view at 16:9
/// on the painted desk, 54% on the plan's map, CAM.md); without
/// the map, the knobs' fallback pose over the mat's centre. It is raised above the art camera's
/// priority while on, so the art camera's brain blends. The blend's time and
/// style come from the one CinemachineCore.GetBlendOverride hook (installed
/// once, statically, answering for the live reading view only, so no day's
/// dead view stays chained in it: BUG-73e; its one delegate made once, so a
/// view change allocates nothing: BUG-65e), a cut when motion is still
/// (Reduced Motion or no intensity), read at each blend (BUG-64b). Every
/// move is tagged with its cause for the QA camera logger
/// (QaSignals.TagCamera): a view key, or the D1 drop tilt when a paper
/// landed on the desk that frame (DeskController.PaperExamined); a tilt asked
/// for with no cause and no paper landing (an older caller: TAB, the guide's
/// day-start page) stays untagged, so the logger shows it. The art camera is
/// never moved. Unbound (no art Cinemachine camera), the mat never shows.
/// </para>
/// <para>
/// The reading camera's share of the live camera state (ReadingBlend): once
/// a frame, after the brain moves the camera, 0 in the office pose, 1 in the
/// reading pose, the blend's own eased weight between (a blend from the
/// middle of another counted through its nested blend). The QA rig's steady
/// check reads it (QaGame). Nothing draws by it: the painted desk shows one
/// paint in both views (D57; Saleh's playtest of 2026-11-07, item 13), so
/// only the camera moves on the switch.
/// </para>
/// </summary>
public sealed class DeskView : MonoBehaviour
{
    /// <summary>The desk tuning (the reading view's knobs, the desk's top).</summary>
    [SerializeField] private DeskConfigSO config;

    /// <summary>The reading view's camera (inactive until bound; priority 0 while the view is off).</summary>
    [SerializeField] private CinemachineCamera deskCamera;

    /// <summary>The mat's click box (the desk's clamp area just under its plane, laid by the office binder; inactive while the toggle is not live).</summary>
    [SerializeField] private ClickCatcher mat;

    /// <summary>The "▲ Back" control on the office overlay (optional; inactive until the Back control is live): a click returns.</summary>
    [SerializeField] private Button backButton;

    /// <summary>The desk camera sits this far above the art office's camera while on (the binder raises that one first; audit R5-015).</summary>
    private const int PriorityAboveOffice = 1;

    /// <summary>The desk camera's priority while off: under the art office's.</summary>
    private const int IdlePriority = 0;

    /// <summary>The live reading view the static blend hook answers for (null: none; a destroyed day's view is never asked).</summary>
    private static DeskView _hookOwner;

    /// <summary>The blend hook that was there before ours (another system's; none today), asked for every other blend.</summary>
    private static CinemachineCore.GetBlendOverrideDelegate _before;

    /// <summary>Our blend hook, made once (BUG-65e/73e): Unity compiles C# 9, which caches no delegate made from a static method group, so converting <see cref="OwnersBlend"/> in <see cref="Hook"/> made a new delegate on every view change.</summary>
    private static readonly CinemachineCore.GetBlendOverrideDelegate Ours = OwnersBlend;

    /// <summary>The reading camera's share of the live camera state (0 the office pose, 1 the reading pose, the blend's eased weight between): the QA rig's steady check reads it (QaGame); nothing draws by it (D57).</summary>
    public static float ReadingBlend { get; private set; }

    /// <summary>True while papers may be opened, lifted to read and tinted or picked (D82: only in the desk view); always true while no desk view is bound (a room without the art office's cameras cannot tilt).</summary>
    public static bool PapersOpen => DeskViewRules.PapersOpen(_liveBound, _liveOn);

    private static bool _liveBound, _liveOn;

    /// <summary>Seconds left of the move between the desk view and the office view (0 when it is still): from the frame the view turns until the blend ends, so a new speech bubble waits for the camera to settle (V7: a bubble placed through the moving camera lay over the brass plate and the bell).</summary>
    public static float MoveSecondsLeft => _hookOwner != null ? DeskViewRules.MoveSecondsLeft(_hookOwner.MoveClock(), _hookOwner._moveSeconds) : 0f;

    /// <summary>How deep a blend from the middle of another blend is followed (Cinemachine nests one per interrupted blend).</summary>
    private const int MaxNestedBlends = 8;

    private CinemachineCamera _office;
    private int _onPriority;
    private Vector3 _matCentre;
    private float _posedAspect = -1f;
    private float _readingFov;
    private bool _toggleLive;
    private DeskController _desk;
    private int _paperLandedFrame = -1;
    private bool _backLive;
    private int _backLiveSince;
    private bool _scrollInLive;
    private int _scrollInLiveSince;
    private float _sinceMove;
    private int _sinceMoveFrame = -1;
    private float _moveSeconds;
    private CanvasGroup _backGroup;
    private readonly List<RaycastResult> _hits = new List<RaycastResult>();

    /// <summary>True while the camera is (or is blending) over the desk.</summary>
    public bool IsOn { get; private set; }

    /// <summary>Why the view last turned on or off (the D1 drop tilt or a view key): the push-in that follows is tagged with it (CameraFeel).</summary>
    public CameraMoveCause LastCause { get; private set; } = CameraMoveCause.ViewKey;

    /// <summary>The office view's level forward on the desk (Bind; +z before): the papers lie upright along it, toward the chair.</summary>
    public Vector3 LevelForward { get; private set; } = Vector3.forward;

    /// <summary>True once posed from the art office's Cinemachine camera (Bind): the view can tilt, so the papers on the desk move only while it is on (BoothRules).</summary>
    public bool IsBound => _office != null;

    /// <summary>The reading view's field of view at rest (degrees): the solved pose's lens, once the push-in has settled (CameraFeel widens it by the push-in while it moves).</summary>
    public float ReadingFov => _readingFov;

    /// <summary>The office view's controls' opacity (BUG-32b): 0 while the reading view is on, fading in over the last third of the move back (CityView's pull tabs).</summary>
    public float OfficeControlsAlpha => IsOn ? 0f : DeskViewPose.ControlAlpha(MoveClock(), _moveSeconds);

    /// <summary>The "▲ Back" control (the guide points at it for a thing only the office view shows), or null.</summary>
    public RectTransform BackControl => backButton != null ? (RectTransform)backButton.transform : null;

    /// <summary>Raised after the view turns on or off.</summary>
    public event Action Changed;

    /// <summary>Forgets the static hook's state when the game starts without a domain reload (the hook itself stays installed and answers for no view).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetHook()
    {
        _hookOwner = null;
        _before = null;
        ReadingBlend = 0f;
        _liveBound = _liveOn = false;
    }

    private void OnEnable() => CinemachineCore.CameraUpdatedEvent.AddListener(HandleCameraUpdated);

    /// <summary>A disabled view's share is 0 (the next live view sets it again).</summary>
    private void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(HandleCameraUpdated);
        SetReadingBlend(0f);
    }

    /// <summary>A brain moved its camera: the reading camera's share of its state is kept (only for a brain that drives the reading camera's channel).</summary>
    private void HandleCameraUpdated(CinemachineBrain brain)
    {
        if (brain == null || deskCamera == null || _office == null || !brain.IsValidChannel(deskCamera))
            return;
        CinemachineBlend blend = brain.ActiveBlend;
        SetReadingBlend(blend != null ? ShareOf(blend, 0) : ReferenceEquals(brain.ActiveVirtualCamera, deskCamera) ? 1f : 0f);
    }

    /// <summary>The reading camera's share of <paramref name="blend"/>: its weight in each end, mixed by the blend's eased weight.</summary>
    private float ShareOf(CinemachineBlend blend, int depth) =>
        DeskViewPose.BlendShare(blend.BlendWeight, ShareOf(blend.CamA, depth), ShareOf(blend.CamB, depth));

    /// <summary>1 for the reading camera, its share for a blend from the middle of another (nested), else 0.</summary>
    private float ShareOf(ICinemachineCamera camera, int depth)
    {
        if (ReferenceEquals(camera, deskCamera))
            return 1f;
        if (camera is NestedBlendSource nested && nested.Blend != null && depth < MaxNestedBlends)
            return ShareOf(nested.Blend, depth + 1);
        return 0f;
    }

    /// <summary>Keeps the share.</summary>
    private static void SetReadingBlend(float share) => ReadingBlend = share;

    private void Awake()
    {
        if (mat != null)
        {
            mat.onClick.AddListener(ClickIn);
            mat.gameObject.SetActive(false);
        }
        if (backButton != null)
        {
            backButton.onClick.AddListener(Back);
            if (!backButton.TryGetComponent(out _backGroup))
                _backGroup = backButton.gameObject.AddComponent<CanvasGroup>();
            backButton.gameObject.SetActive(false);
        }
    }

    /// <summary>A destroyed view stops being the one the blend hook answers for, and stops listening to the desk.</summary>
    private void OnDestroy()
    {
        if (_hookOwner == this)
        {
            _hookOwner = null;
            _liveBound = _liveOn = false;
        }
        if (_desk != null)
            _desk.PaperExamined -= HandlePaperLanded;
    }

    /// <summary>A paper landed on the desk (a drop or a click sent it there): a parameterless TiltIn this frame is the D1 drop tilt.</summary>
    private void HandlePaperLanded(int paper) => _paperLandedFrame = Time.frameCount;

    /// <summary>
    /// Poses the reading camera from the art office's camera
    /// <paramref name="office"/> and the mat's centre (the office binder, once
    /// the art office is bound and the desk home map laid): the solved pose at
    /// the screen's aspect (or the knobs' fallback), the lens copied with the
    /// solved field of view. The camera then waits at priority 0; the push-in,
    /// breathing and impulses attach (CameraFeel).
    /// </summary>
    public void Bind(CinemachineCamera office, Vector3 matCentre)
    {
        if (office == null || deskCamera == null || config == null)
            return;

        _office = office;
        _liveBound = true;
        _liveOn = IsOn;
        _matCentre = matCentre;
        Vector3 level = Vector3.ProjectOnPlane(office.transform.forward, Vector3.up);
        if (level.sqrMagnitude < 1e-6f)
            level = Vector3.ProjectOnPlane(office.transform.up, Vector3.up);
        LevelForward = level.normalized;
        Pose();
        if (_desk == null)
        {
            _desk = FindAnyObjectByType<DeskController>();
            if (_desk != null)
                _desk.PaperExamined += HandlePaperLanded;
        }
        _onPriority = office.Priority.Value + PriorityAboveOffice;
        deskCamera.Priority = IsOn ? _onPriority : IdlePriority;
        deskCamera.gameObject.SetActive(true);
        Hook(this);
        CameraFeel.Attach(this, office, deskCamera); // the cameras' breathing, impulses and the reading push-in
    }

    /// <summary>
    /// The reading pose at the screen's aspect: on the desk home map in use
    /// (DeskLayout bound; DeskLayoutSettings.Homes: the painted desk's
    /// measured map while it shows, else the plan's), LensFit.Reading framing
    /// DeskViewPose.Targets in the desk's frame below the overlay's top band
    /// of chrome (DeskViewPose.TopMargin), its bottom row kept on the desk's
    /// top (DeskLayoutSettings.deskTop); otherwise the knobs' fallback over
    /// the mat's centre. The lens is the office's with the knobs' field of
    /// view.
    /// </summary>
    private void Pose()
    {
        DeskViewTuning tuning = config.deskView;
        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : LensFit.DesignAspect;
        _posedAspect = aspect;
        LensSettings lens = _office.Lens;
        if (tuning.fieldOfView > 0f)
            lens.FieldOfView = tuning.fieldOfView;
        _readingFov = lens.FieldOfView;
        float pitch = DeskViewPose.Pitch(tuning);
        Quaternion look = Quaternion.LookRotation(LevelForward, Vector3.up) * Quaternion.Euler(pitch, 0f, 0f);

        // D81: the mat framing: straight down on the mat, its width filling the knob's share (the click's view; papers big). The rack framing: the old solve
        // (the stamp rack whole, the mat smaller), at a pitch under 90 as that solve needs: the stamps' view (TAB, the tab), panned to from the mat framing.
        _matPose = _rackPose = null;
        if (DeskLayout.Bound && config.layout != null)
        {
            DeskFrame frame = DeskLayout.Frame;
            if (DeskViewPose.MatFit(tuning, DeskLayout.Mat.Rect, _readingFov, aspect, out var fit))
                _matPose = PoseAt(frame, new ReadingPose(fit.aimX, fit.aimY, fit.distance, 0f), pitch);
            float rackPitch = Mathf.Min(pitch, DeskViewPose.RackPitch);
            if (LensFit.Reading(DeskViewPose.Targets(tuning, DeskLayout.Mat.Rect, config.layout.Homes), rackPitch, _readingFov, aspect,
                                DeskViewPose.TopMargin(tuning, aspect), tuning.bottomMargin, tuning.sideMargin, FrontEdge(config.layout.deskTop.Rect), out ReadingPose rack))
                _rackPose = PoseAt(frame, rack, rackPitch);
            _matPose ??= _rackPose;
            _rackPose ??= _matPose;
        }
        if (_matPose != null)
        {
            _frameBlend = Wide ? 1f : 0f;
            ApplyFraming();
        }
        else
        {
            Vector3 right = Vector3.Cross(Vector3.up, LevelForward);
            Vector3 aim = _matCentre + right * tuning.aimRight + LevelForward * tuning.aimForward;
            (float back, float up) = DeskViewPose.Offset(tuning);
            deskCamera.transform.SetPositionAndRotation(aim - LevelForward * back + Vector3.up * up, look);
        }
        deskCamera.Lens = lens;
    }

    /// <summary>A camera pose: its place and turn.</summary>
    private sealed class CameraPose
    {
        public Vector3 Position;
        public Quaternion Rotation;
    }

    private CameraPose _matPose, _rackPose;

    /// <summary>The pose that aims at <paramref name="pose"/>'s point on the desk from its distance, pitched <paramref name="pitch"/> degrees, along the desk's forward.</summary>
    private static CameraPose PoseAt(DeskFrame frame, ReadingPose pose, float pitch)
    {
        float p = pitch * Mathf.Deg2Rad;
        Vector3 aim = frame.Point(new Vector2(pose.AimX, pose.AimY));
        return new CameraPose
        {
            Position = aim - frame.Forward * (pose.Distance * Mathf.Cos(p)) + Vector3.up * (pose.Distance * Mathf.Sin(p)),
            Rotation = Quaternion.LookRotation(frame.Forward, Vector3.up) * Quaternion.Euler(pitch, 0f, 0f)
        };
    }

    /// <summary>True while the view holds (or pans to) the rack framing: the stamp rack whole, the mat smaller (the stamps' view).</summary>
    public bool RackFraming => _rackFrame;

    private bool _rackFrame;

    /// <summary>True while the wide framing is held to show the rulebook's pocket (U4: the pocket lies left of the mat, off the mat framing's screen; DeskViewRules.PocketInView).</summary>
    private bool _pocketFrame;

    private DeskRulebook _pocket;

    /// <summary>The wide framing (the rack framing's pose) is wanted: for the stamps' rack or for the folder's pocket.</summary>
    private bool Wide => _rackFrame || _pocketFrame;

    /// <summary>Lets the desk view show the pocket of <paramref name="book"/> by the wide framing when the player reaches for it (BoothCoordinator).</summary>
    public void WatchPocket(DeskRulebook book) => _pocket = book;

    /// <summary>How far the desk camera has panned from the mat framing (0) to the rack framing (1).</summary>
    private float _frameBlend;

    /// <summary>Puts the desk camera between the two framings, eased.</summary>
    private void ApplyFraming()
    {
        if (_matPose == null || deskCamera == null)
            return;
        float e = DeskZones.Ease(_frameBlend);
        deskCamera.transform.SetPositionAndRotation(Vector3.LerpUnclamped(_matPose.Position, _rackPose.Position, e), Quaternion.Slerp(_matPose.Rotation, _rackPose.Rotation, e));
    }

    /// <summary>Takes the view to the rack framing for the stamps (the tab, TAB: DeskStampTray): tilts in if it is off, or pans from the mat framing over the view's seconds. D81: the click's view shows the mat big and the rack only at its edge; the stamps need the rack whole.</summary>
    public void ShowRack()
    {
        if (IsOn)
        {
            if (!_rackFrame)
                QaSignals.TagCamera(CameraMoveCause.ViewKey, DeskViewPose.Seconds(config.deskView, UiMotion.Amount.Still)); // the pan is a view key's move for the QA camera logger
            _rackFrame = true;
            return;
        }
        _rackAsked = true;
        TiltIn(CameraMoveCause.ViewKey);
        _rackAsked = false;
    }

    private bool _rackAsked;

    /// <summary>The pointer's place across the screen (0 left edge, 1 right edge; 1 without a mouse).</summary>
    private static float PointerShare() => Mouse.current != null && Screen.width > 0 ? Mouse.current.position.ReadValue().x / Screen.width : 1f;

    /// <summary>The desk's front edge (the side by the chair) in the desk's frame.</summary>
    private static float FrontEdge(DeskRect deskTop) => deskTop.CentreY - deskTop.Height / 2f;

    /// <summary>Where the reading view's ray through <paramref name="viewport"/> (0..1 each, from the bottom left) meets the level plane at <paramref name="height"/>: what of the desk the view shows there at rest (false while unbound, or for a ray that never comes down to it); <paramref name="matFraming"/>: in the mat framing, which crops the mat on a wide screen (the paper's rest area, D81), else in the rack framing (the widest).</summary>
    public bool TryViewPoint(Vector2 viewport, float height, out Vector3 point, bool matFraming = false)
    {
        point = default;
        if (_office == null || deskCamera == null)
            return false;
        // What the view shows at rest is the rack framing (the widest: the old reading view): the counter strip and the desk's rest area follow it (DeskCounter.Edges, DeskController.InViewFrame), whatever framing the camera holds now (D81: the mat framing crops the mat).
        CameraPose pose = matFraming && _matPose != null ? _matPose : _rackPose;
        Vector3 position = pose != null ? pose.Position : deskCamera.transform.position;
        Quaternion turn = pose != null ? pose.Rotation : deskCamera.transform.rotation;
        float tan = Mathf.Tan(_readingFov * 0.5f * Mathf.Deg2Rad);
        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
        Vector3 ray = turn * Vector3.forward + turn * Vector3.up * ((viewport.y * 2f - 1f) * tan) + turn * Vector3.right * ((viewport.x * 2f - 1f) * tan * aspect);
        if (ray.y > -1e-5f)
            return false;
        float along = (height - position.y) / ray.y;
        point = position + ray * along;
        return along > 0f;
    }

    /// <summary>The scenarios' and the QA rig's toggle: into the desk view, or back (only while the toggle is live).</summary>
    public void Toggle()
    {
        if (_toggleLive)
            Set(!IsOn, CameraMoveCause.ViewKey);
    }

    /// <summary>A plain click on the desk, the mat or a paper in the office view (D81: click the desk for the top view): eases into the desk view. In the desk view a click on the mat does nothing (Tab, Back or the wheel leave it); a drag or a drop never calls it (the EventSystem sends no click after a drag).</summary>
    public void ClickIn()
    {
        if (_toggleLive && !IsOn)
            Set(true, CameraMoveCause.ViewKey);
    }

    /// <summary>Tilts into the reading view for a document laid on the desk (D1: the drop tilt, tagged so when a paper landed this frame; from an older caller that names no cause and lands no paper, the move stays untagged so the QA camera logger shows it; no-op if it is on, or while the desk takes no input).</summary>
    public void TiltIn() => TiltIn(_paperLandedFrame == Time.frameCount ? CameraMoveCause.DeskDropTilt : CameraMoveCause.Untagged);

    /// <summary>Tilts into the reading view for <paramref name="cause"/> (the PC's "&lt; Desk" button: a view key; no-op if it is on, or while the desk takes no input).</summary>
    public void TiltIn(CameraMoveCause cause)
    {
        if (_toggleLive)
            Set(true, cause);
    }

    /// <summary>Returns to the office view (no-op if it is off): a right-click or Esc with nothing else to back out of, the next traveller called, the PC opened, a newsletter: each a view key's consequence.</summary>
    public void Return() => Set(false, CameraMoveCause.ViewKey);

    /// <summary>Shows the mat's click box (a click toggles) and lets the view tilt in, or not (BoothCoordinator: BoothRules.DeskViewAllowed); never while unbound.</summary>
    public void SetToggleLive(bool live)
    {
        _toggleLive = live && _office != null;
        if (mat != null && mat.gameObject.activeSelf != _toggleLive)
            mat.gameObject.SetActive(_toggleLive);
    }

    /// <summary>Shows the "▲ Back" control and lets the wheel rolled up return, from the next frame on, or hides it (BoothCoordinator: BoothRules.DeskViewBackLive).</summary>
    public void SetBackLive(bool live)
    {
        if (live && !_backLive)
            _backLiveSince = Time.frameCount;
        _backLive = live;
        if (backButton != null && backButton.gameObject.activeSelf != live)
        {
            backButton.gameObject.SetActive(live);
            ShowBack();
        }
    }

    /// <summary>Lets the wheel rolled down over the empty mat tilt in, from the next frame on (BoothCoordinator: BoothRules.NormalViewLive); never while unbound.</summary>
    public void SetScrollInLive(bool live)
    {
        live &= _office != null;
        if (live && !_scrollInLive)
            _scrollInLiveSince = Time.frameCount;
        _scrollInLive = live;
    }

    /// <summary>
    /// Re-poses the camera when the screen's aspect changed. While on: the
    /// wheel rolled up returns while the Back control is live. While off: the
    /// wheel rolled down with the pointer on the empty mat (nothing above it
    /// takes the pointer, no UI) tilts in. (A right-click and Esc are the one
    /// input model's: OfficeControls.) The Back control fades in over the
    /// move's last third and hides while something is held.
    /// </summary>
    private void Update()
    {
        MoveClock(); // the move's clock steps every frame, read or not
        if (_matPose != null)
        {
            bool pocketWas = _pocketFrame;
            _pocketFrame = IsOn && _pocket != null && _pocket.isActiveAndEnabled && _pocket.HasPocket
                && DeskViewRules.PocketInView(_pocketFrame, _pocket.Pocketed, _pocket.PocketBusy, PointerShare(), config.deskView.pocketEdge, config.deskView.pocketHold);
            if (_pocketFrame != pocketWas && !_rackFrame)
                QaSignals.TagCamera(CameraMoveCause.ViewKey, DeskViewPose.Seconds(config.deskView, UiMotion.Amount.Still)); // the pocket's pan is a view move for the QA camera logger, as the rack's is (ShowRack)
            float goal = Wide ? 1f : 0f;
            if (_frameBlend != goal)
            {
                float seconds = DeskViewPose.Seconds(config.deskView, UiMotion.Amount.Still);
                _frameBlend = seconds > 0f ? Mathf.MoveTowards(_frameBlend, goal, UiMotion.Delta(Time.unscaledDeltaTime) / seconds) : goal;
                ApplyFraming();
            }
        }
        if (_office != null && Screen.height > 0 && !Mathf.Approximately((float)Screen.width / Screen.height, _posedAspect))
        {
            Pose();
            CameraFeel.Attach(this, _office, deskCamera);
        }

        Mouse mouse = Mouse.current;
        float scroll = mouse != null ? mouse.scroll.ReadValue().y : 0f;
        if (IsOn)
        {
            if (_backLive && _backLiveSince < Time.frameCount && scroll > 0f)
                Return();
        }
        else if (_scrollInLive && _scrollInLiveSince < Time.frameCount && scroll < 0f && mouse != null && OnMat(mouse.position.ReadValue()))
        {
            Set(true, CameraMoveCause.ViewKey);
        }
        ShowBack();
    }

    /// <summary>The Back control's opacity: in only over the last third of the move into the view (DeskViewPose.ControlAlpha), none while something is held or a paper is lifted to read (D76); it takes clicks once it shows.</summary>
    private void ShowBack()
    {
        if (_backGroup == null || !backButton.gameObject.activeSelf)
            return;
        float alpha = IsOn && !HoldRegistry.Desk.IsHolding && !DeskDocument.ReadLifted ? DeskViewPose.ControlAlpha(MoveClock(), _moveSeconds) : 0f;
        if (_backGroup.alpha != alpha)
        {
            _backGroup.alpha = alpha;
            _backGroup.blocksRaycasts = _backGroup.interactable = alpha > 0f;
        }
    }

    /// <summary>
    /// The seconds since the view last turned (Set), on the game feel's
    /// clock: UiMotion.Delta, real time or a fixed-rate capture's step
    /// (Unity's unscaled time ignores a capture). The blend's game time
    /// takes the same step at a time scale of 1, so the controls' fade keeps
    /// to the blend in a recording too (CAM round 9). Stepped once a frame by
    /// its first reader (this view's Update, or CityView's pull tabs before
    /// it).
    /// </summary>
    private float MoveClock()
    {
        if (_sinceMoveFrame != Time.frameCount)
        {
            _sinceMoveFrame = Time.frameCount;
            _sinceMove += UiMotion.Delta(Time.unscaledDeltaTime);
        }
        return _sinceMove;
    }

    /// <summary>The Back control's click (only while it is live).</summary>
    private void Back()
    {
        if (_backLive)
            Return();
    }

    /// <summary>True when the mat is the first thing under the screen point (so no UI and no paper or prop covers it there).</summary>
    private bool OnMat(Vector2 screen)
    {
        GameObject handler = TopHandler(screen, out bool any);
        return any && mat != null && mat.gameObject.activeInHierarchy && handler == mat.gameObject;
    }

    /// <summary>The click handler of the first hit under a screen point (<paramref name="any"/>: something was hit).</summary>
    private GameObject TopHandler(Vector2 screen, out bool any)
    {
        any = false;
        EventSystem events = EventSystem.current;
        if (events == null)
            return null;

        _hits.Clear();
        events.RaycastAll(new PointerEventData(events) { position = screen }, _hits);
        if (_hits.Count == 0)
            return null;
        any = true;
        return ExecuteEvents.GetEventHandler<IPointerClickHandler>(_hits[0].gameObject);
    }

    /// <summary>Turns the view on or off for <paramref name="cause"/>: never while unbound, and never while the player holds something (BUG-55c); the move is tagged for the QA camera logger over the blend's seconds (an unknown cause is left untagged, for the logger to show).</summary>
    private void Set(bool on, CameraMoveCause cause)
    {
        if (on == IsOn || (on && _office == null) || HoldRegistry.Desk.IsHolding)
            return;

        if (on)
        {
            _rackFrame = _rackAsked; // an entry other than the stamps' shows the mat framing
            _pocketFrame = false;
            _frameBlend = _rackFrame ? 1f : 0f;
            ApplyFraming();
        }
        IsOn = on;
        _liveOn = on;
        LastCause = cause;
        _sinceMove = 0f;
        _sinceMoveFrame = Time.frameCount;
        _moveSeconds = DeskViewPose.Seconds(config.deskView, UiMotion.Amount.Still);
        if (cause != CameraMoveCause.Untagged)
            QaSignals.TagCamera(cause, _moveSeconds);
        Hook(this);
        deskCamera.Priority = on ? _onPriority : IdlePriority;
        ShowBack();
        Changed?.Invoke();
    }

    /// <summary>Makes <paramref name="owner"/> the view the blend hook answers for, installing the static hook once (a hook that was there before it is kept and asked for every other blend). Allocates nothing: it runs on every view change (the one delegate is <see cref="Ours"/>).</summary>
    private static void Hook(DeskView owner)
    {
        _hookOwner = owner;
        CinemachineCore.GetBlendOverrideDelegate current = CinemachineCore.GetBlendOverride;
        if (ReferenceEquals(current, Ours))
            return;
        _before = current;
        CinemachineCore.GetBlendOverride = Ours;
    }

    /// <summary>The blend to or from the live reading view's camera: the knob's seconds, eased (a cut when motion is still: Reduced Motion or no intensity, read now); any other blend is left to the hook before ours, or the brain's own.</summary>
    private static CinemachineBlendDefinition OwnersBlend(ICinemachineCamera from, ICinemachineCamera to, CinemachineBlendDefinition fallback, UnityEngine.Object owner)
    {
        DeskView view = _hookOwner;
        if (view == null || view.deskCamera == null || view.config == null || (!ReferenceEquals(from, view.deskCamera) && !ReferenceEquals(to, view.deskCamera)))
            return _before != null ? _before(from, to, fallback, owner) : fallback;

        float seconds = DeskViewPose.Seconds(view.config.deskView, UiMotion.Amount.Still);
        return seconds > 0f
            ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, seconds)
            : new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
    }
}
