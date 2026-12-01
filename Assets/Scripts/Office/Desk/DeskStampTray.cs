using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The stamp rack with the two daters (the desk machine spec §1-2; Saleh
/// 2026-10-07: "the stamps need to be retro two-click stamps … one saying
/// approved, one denied"; before it, 2026-10-06: Papers, Please's grey tab,
/// TAB, and "two stamps that I physically move ... I should be able to stamp
/// anywhere on the document"). The rack stands on its own home off the paper
/// mat (Saleh's D4, the desk plan v2 of 2026-10-18, after his 1018a playtest:
/// "we need a better location for the stamp drawer it is in the way";
/// DeskLayoutSettings.stampRack, laid by the office binder: Lay); it rests
/// closed toward the chair, out of frame, and slides to that home when the desk view
/// is on (MoveDrawer; 2026-11-28: "the stamp drawer is always visible??"); laid, it gets a drawn contact shadow in the cel kit's ink
/// under its footprint (PaperDepth.Shadow, as the papers have). Its brass
/// mechanism (BrassDrawer: a lever, a rack and pinion, a cradle per dater)
/// stands the daters up the moment a case begins, DENIED then APPROVED, each
/// locking upright with a click, and folds them down as it ends
/// (DrawerSequence's cradles; the drawer's old invisible slide, which held
/// them back about 0.34 s a case, is gone: BUG-73b). The tab on the screen's
/// top edge ("STAMPS" beside "TAB") and the TAB key (OfficeControls) take the
/// player to the reading view, and the daters lift in their cradles to
/// answer (ToggleRack; TAB again goes back; the tab shows in the office view
/// only; whether the reading view frames the rack is CAM's LensFit, asked
/// for in docs/pending/STAMP.md). A dater takes input once its
/// cradle is locked and while it is not mid-stroke. Without the drawer's art
/// the built rack (a lip with end caps) holds them upright all the time. The
/// rack holds the DENIED dater (left) and the APPROVED dater (right),
/// self-inking daters after Saleh's S-401 reference, built under a prop
/// contract (a root with Body, Frame, Die, Wheels and Button: the art may
/// replace the meshes): a glossy body, deep green on APPROVED and red on
/// DENIED (Saleh 2026-10-07: "easy to tell apart"), with a window on top
/// showing the die's print, a white frame, the date wheels seen through it
/// and a lighter side button. In the rack a dater the pointer is over lifts a
/// few millimetres and, as the hand nears, tips toward it. A dater is moved,
/// not the paper: left-press and drag it (its DeskDraggable; it is the desk's
/// hold while carried, HoldRegistry) and its die is carried straight above
/// the spot the pointer shows on the papers; letting go strokes it on what
/// the player sees under the pointer (StampTarget.Pick: the top-most thing,
/// a folder's edge passed over for the paper under it), then it goes back to
/// its place in the rack on a firm spring and seats with a click. Stamping is
/// drag-only (Saleh's 1016a playtest: "should be dragging"): a click or a
/// held press on a hanging dater strokes nothing. A stroke (all motion on
/// MotionKnobs' springs): the press clack as it starts (the die flipping off
/// the pad: Saleh's "cha-ka", the deep one on DENIED, the pitch ±3 % a press),
/// the dater rises a little (stampLift) and slams down exactly onto the
/// surface it met (StampTarget.StrokeDrop: no sink into a stack or the
/// folder), its body sinks over its frame against the stiff Dater spring and
/// squashes; as it bottoms out the impression lands (DaterImpressionArt: the
/// outline word, the date in red, BY: the clerk's id; its ink fading with the
/// pad over the shift, DaterInk) and the hit comes (FeelDirector: the
/// hit-stop and the camera's impulse); on release the second clack and the
/// body springs up past its rest. The verdict's ink is owed from the press
/// (StampInk): whatever ends the stroke first, it prints exactly once, so
/// the ink always matches the recorded verdict. Each morning the date
/// wheels still show yesterday; the first time a dater is picked up that day
/// they roll to today, one ratchet click per notch (DaterWheels). The side
/// button re-inks the pad (a squish). A stroke prints only on the passport,
/// anywhere on it, once (StampFlow: the other dater, another paper or the
/// rulebook are refused with a thunk, a bounce off the paper and a note);
/// over the bare desk the die thumps the wood (stamp_miss), bounces off it
/// and the dater goes back; over the rack, a machine or any other prop (a
/// collider or the rack's box under the die's footprint) it does not stroke
/// at all and just goes back. Then the stamped passport dropped on the
/// counter hands the papers back (HandBack), and that commits the verdict
/// (Saleh 2026-10-07: no extra step): APPROVED spins the portal up, DENIED sends the traveller back; the
/// desk's DETAIN button commits the third verdict any time (Commit). A
/// right-click or Esc drops a carried dater back into the rack
/// (ControlRules.BackOut). The daters take input while BoothRules.StampsLive;
/// the tab shows while BoothRules.PropsLive, in the office view. Reduced
/// Motion cuts every stroke and drops the bounce. Build Office UI builds the
/// tab, the hint, the audio source, the rack, its shadow and the daters; the
/// office binder lays the rack.
/// </summary>
public sealed class DeskStampTray : MonoBehaviour
{
    /// <summary>The desk tuning (the daters' hover, the rack's scale, the ink, a note's time, the contact shadow's spread and darkness).</summary>
    [SerializeField] private DeskConfigSO config;

    /// <summary>The reading view (optional): TAB and the tab take the player to it (ToggleRack); the tab hides while it is on.</summary>
    [SerializeField] private DeskView deskView;

    /// <summary>The desk plane (the daters are dragged over it).</summary>
    [SerializeField] private DeskSurface surface;

    /// <summary>The rack in the office (the brass drawer or the built lip, the two daters): shown when the desk view is on (MoveDrawer), else closed out of frame toward the chair.</summary>
    [SerializeField] private Transform rack;

    /// <summary>The brass drawer's mechanism on the rack (optional: the built rack has none; its daters stand all the time).</summary>
    [SerializeField] private BrassDrawer drawer;

    /// <summary>The rack's contact shadow (optional; the papers' shadow material): Lay draws it under the rack's footprint.</summary>
    [SerializeField] private MeshFilter contactShadow;

    /// <summary>The tab on the screen's top edge ("STAMPS" beside its "TAB" key): a click takes the player to the stamps (ToggleRack).</summary>
    [SerializeField] private Button tab;

    /// <summary>The APPROVED dater's click box: its root (the prop contract's Body, Frame, Die, Wheels and Button are its children), with its DeskDraggable.</summary>
    [SerializeField] private Clickable approvedStamp;

    /// <summary>The DENIED dater's click box.</summary>
    [SerializeField] private Clickable deniedStamp;

    /// <summary>The APPROVED dater's die: its centre, at the dater's foot, is where it presses.</summary>
    [SerializeField] private Transform approvedDie;

    /// <summary>The DENIED dater's die.</summary>
    [SerializeField] private Transform deniedDie;

    /// <summary>The hint at the top right (the next step, or a note); its parent is its plate.</summary>
    [SerializeField] private TMP_Text hint;

    /// <summary>Plays the clacks, the wheels' clicks, the squish and a refusal's thunk (optional).</summary>
    [SerializeField] private AudioSource sound;

    /// <summary>The physics layers a dater's aim meets documents on (the Interactable layer).</summary>
    [SerializeField] private LayerMask paperLayers = ~0;

    /// <summary>How near the rulebook folder's edge (metres) a dater's aim may meet it and still land on the paper under that edge (StampTarget.Pick).</summary>
    [SerializeField, Min(0f)] private float folderEdge = 0.02f;

    /// <summary>The papers' style: the daters print its verdict words (FormStyleSO.approvedStamp, deniedStamp).</summary>
    [SerializeField] private FormStyleSO style;

    /// <summary>The face the date and the BY line print in (its SDF atlas readable: GeistMono-Bold SDF).</summary>
    [SerializeField] private TMP_FontAsset daterFont;

    /// <summary>The APPROVED dater's clacks: the press (the die flips off the pad) and the release (Saleh's stamp_real_cha_ka, split at its gap).</summary>
    [SerializeField] private AudioClip approvedPress, approvedRelease;

    /// <summary>The DENIED dater's clacks (the deep cha-ka).</summary>
    [SerializeField] private AudioClip deniedPress, deniedRelease;

    /// <summary>The angle (degrees about a wheel's axis) that turns its first notch to face the chair; notch k is k steps on.</summary>
    [SerializeField] private float wheelFacing;

    /// <summary>How far a refused dater bounces off the paper (metres; the feel bible's B4: 6 mm, Elastic).</summary>
    private const float Bounce = 0.006f;

    /// <summary>The longest ray a dater casts straight down, and the longest pointer ray a carried dater aims along (metres).</summary>
    private const float RayLength = 0.5f, AimLength = 10f;

    /// <summary>How far (metres, on the desk) the point the pointer showed may lie from straight under the die before the press looks straight down instead (the carry clamped at the desk's edge).</summary>
    private const float AimSlack = 0.02f;

    /// <summary>How far a print may turn either way (degrees): a hand's slight twist.</summary>
    private const float PrintTwist = 1.6f;

    /// <summary>How much the press's pitch varies either way (Saleh's sounds: ±3 % a press).</summary>
    private const float PitchSpread = 0.03f;

    /// <summary>The rack's answer to the hand (the feel bible's B3): a dater the pointer is over lifts this far in its cradle (metres), and one the hand nears within TipReach (metres) tips toward it, up to TipDegrees.</summary>
    private const float HoverLift = 0.003f, TipReach = 0.06f, TipDegrees = 5f;

    /// <summary>How far a dater seating in its cradle dips (metres: the cradle's lock bounce), and how far its handle wobbles as the stroke springs up (degrees: its follow-through).</summary>
    private const float SeatDip = 0.0015f, WobbleDegrees = 2f;

    /// <summary>How far above the desk the rack's contact shadow lies (metres): clear of the desk's top for the depth test.</summary>
    private const float ShadowLift = 0.0004f;

    /// <summary>How high over the desk's plane something under a die's footprint may reach and still be the bare desk (metres: a sheet's edge, the desk top's own mesh).</summary>
    private const float DeskClear = 0.002f;

    /// <summary>A die's footprint's half-width (metres) when its dater has no click box to size it by.</summary>
    private const float DieHalf = 0.015f;

    /// <summary>Where a stroke is.</summary>
    private enum Stroke
    {
        None,
        Rise,
        Down,
        Up
    }

    /// <summary>One dater of the rack: what it prints, its parts, its place in the rack and its motion. While carried, its drag is the desk's hold (DeskDraggable in HoldRegistry: every desk drag holds through it, DOC-HANDLE); a cancel of that hold cuts the drag and the dater goes back into the rack (PutBack). The tray registers no hold of its own: a second hold for one carry would cancel the first.</summary>
    private sealed class Handle
    {
        public DeskStamp Kind;

        /// <summary>Its lane in the drawer (DrawerSequence.Denied or Approved).</summary>
        public int Lane;
        public Clickable Click;
        public BoxCollider Box;
        public Transform Die;
        public DeskDraggable Drag;
        public Clickable Reink;
        public Transform Body;
        public Vector3 BodyHome;

        /// <summary>The body's foot (its lowest point, body space): it squashes about it.</summary>
        public float BodyFoot;
        public Transform[] Wheels = Array.Empty<Transform>();
        public Quaternion[] WheelBase = Array.Empty<Quaternion>();
        public Spring[] WheelAngle = Array.Empty<Spring>();
        public Renderer Window;
        public Texture2D WindowPrint;

        /// <summary>The wheels' rubber bands (their labels painted for the day's decade).</summary>
        public Texture2D[] Bands = new Texture2D[3];

        /// <summary>Its place and its upright turn in the rack (local).</summary>
        public Vector3 Home;
        public Quaternion HomeTurn = Quaternion.identity;

        /// <summary>Where its stroke started (local): it rises and drops from there.</summary>
        public Vector3 PressedAt;

        /// <summary>When the stroke's rise began.</summary>
        public float RiseFrom;

        /// <summary>How far this stroke drops its die from where it was let go to the surface it met (metres).</summary>
        public float Drop;

        /// <summary>True for a stroke over the bare desk (the wood's thump: no print, no hit).</summary>
        public bool Miss;

        /// <summary>The stroke's depth below PressedAt (metres: the drop, then the body's sink; negative while risen), and the refusal's bounce off the paper.</summary>
        public Spring Depth, Sway;

        /// <summary>The bounce's offset as last applied.</summary>
        public float SwayShown;

        /// <summary>The body's squash on impact (a share of MotionKnobs.stampSquash) and the handle's follow-through wobble (degrees).</summary>
        public Spring Squash, Wobble;

        /// <summary>The hover lift (0 to 1 of HoverLift), the tip toward the hand (degrees) and the seat's dip (metres) in the rack.</summary>
        public Spring Lift, Tip, Seat;

        /// <summary>Which way the hand is, in the rack's plane (local): the dater tips that way.</summary>
        public Vector3 Toward = Vector3.back;

        public Stroke Stroke;
        public bool Contact;
        public float ContactAt;

        /// <summary>The print the stroke owes the passport (StampInk), the paper it lands on and where.</summary>
        public readonly StampInk Ink = new StampInk();
        public DeskDocument PrintOn;
        public Vector2 PrintAt;

        /// <summary>The way back to the rack: 0 to 1 on a spring.</summary>
        public Spring Back;
        public bool Returning;
        public Vector3 ReturnFrom;

        /// <summary>Prints since its pad was last inked, and true once its wheels rolled today.</summary>
        public int Prints;
        public bool Rolled;

        /// <summary>The wheels' clicks still to come in the morning roll (the wheel of each), and when the next one comes.</summary>
        public readonly Queue<int> Clicks = new Queue<int>();
        public float NextClick;
    }

    private readonly StampFlow _flow = new StampFlow();
    private readonly RaycastHit[] _hits = new RaycastHit[64];
    private readonly List<StampCandidate> _candidates = new List<StampCandidate>();
    private readonly List<(Component thing, Vector3 point)> _met = new List<(Component, Vector3)>();
    private readonly List<BoxCollider> _boxes = new List<BoxCollider>();
    private readonly Collider[] _standing = new Collider[32];
    private Handle[] _handles = Array.Empty<Handle>();
    private Handle _carried;
    private int _passport = -1;
    private bool _live;

    /// <summary>True while the daters act: live and in the desk view (DeskViewRules.DatersAct).</summary>
    private bool _acts;

    /// <summary>The pointer's ray the carried dater last aimed along (its die hangs straight above where it met the papers), and whether there is one.</summary>
    private Ray _aimRay;
    private bool _aimed;

    /// <summary>The cradles' motion (DrawerSequence: up while a case is open).</summary>
    private readonly DrawerSequence _drawer = new DrawerSequence();

    /// <summary>The rack's contact shadow's mesh (made when the rack is laid).</summary>
    private Mesh _shadowMesh;

    /// <summary>True while BoothRules.PropsLive shows the tab (it then shows in the office view only).</summary>
    private bool _tabShown;
    private string _noteKey;
    private float _noteUntil;
    private AudioClip _thunk;
    private bool _dated;
    private DateTime _today;
    private string _dateText = string.Empty, _byLine = string.Empty;
    private int _day;
    private int _presses;

    /// <summary>True while the passport carries a verdict (stamped; handed back or not).</summary>
    public bool HasVerdict => _flow.Verdict != DeskStamp.None;

    /// <summary>True while a traveller stands at the desk with their case, not yet committed (DETAIN can take them).</summary>
    public bool TravellerHere => _flow.TravellerHere && !_flow.Committed;

    /// <summary>True while a dater is dragged over the desk (a right-click or Esc drops it back into the rack: CancelCarry).</summary>
    public bool IsCarrying => _carried != null;

    /// <summary>The rack on the desk (the guide's "stamp_rack" target), or null.</summary>
    public Transform Rack => rack;

    /// <summary>True while a dater strokes, bounces, goes back to the rack, seats or rolls its wheels (the probes wait for it).</summary>
    public bool IsMoving
    {
        get
        {
            foreach (Handle h in _handles)
                if (h.Stroke != Stroke.None || h.Returning || !h.Sway.AtRest || !h.Seat.AtRest || !h.Squash.AtRest || h.Clicks.Count > 0)
                    return true;
            return false;
        }
    }

    /// <summary>What the last press did (the probes read it).</summary>
    public StampPress LastPress { get; private set; }

    /// <summary>Where the last press met a paper, the rulebook or the desk (the surface the die strokes onto; the probes read it).</summary>
    public Vector3 LastPressPoint { get; private set; }

    /// <summary>Raised when the verdict or the case changes (the counter's label, the booth's rules, the DETAIN button).</summary>
    public event Action Changed;

    /// <summary>Raised when the case's verdict is committed (the hand-back APPROVED or DENIED, the DETAIN button DETAINED).</summary>
    public event Action<DeskStamp> Decided;

    private void Awake()
    {
        if (tab != null)
            tab.onClick.AddListener(ToggleRack);
        if (deskView != null)
            deskView.Changed += ShowTab;
        _handles = new[] { MakeHandle(DeskStamp.Approved, approvedStamp, approvedDie), MakeHandle(DeskStamp.Denied, deniedStamp, deniedDie) };
        _thunk = CueSounds.Tone("StampThunk", 70f, 0.16f, 0.7f);
        CultureThemeService.LabelsChanged += PrintPlateWords;
        Show();
    }

    /// <summary>The verdict words on the plates (WearWord), as <c>(text, approved)</c>.</summary>
    private readonly List<(TextMeshPro Text, bool Approved)> _plateWords = new List<(TextMeshPro, bool)>();

    /// <summary>Prints the plates' words again in the papers' language and its font (CultureThemeService.LabelsChanged).</summary>
    private void PrintPlateWords()
    {
        foreach ((TextMeshPro text, bool approved) in _plateWords)
        {
            if (text == null)
                continue;
            text.font = UiText.PaperFace(daterFont);
            text.text = Word(approved);
            text.color = Ink(approved);
        }
    }

    /// <summary>A dater of the rack: its parts by the prop contract's names, its drag (carried stampHover over the desk, its die over the pointer's spot) and its side button (re-ink).</summary>
    private Handle MakeHandle(DeskStamp kind, Clickable click, Transform die)
    {
        var handle = new Handle { Kind = kind, Lane = kind == DeskStamp.Denied ? DrawerSequence.Denied : DrawerSequence.Approved, Click = click, Die = die, Back = Spring.At(1f) };
        if (click == null)
            return handle;
        Transform root = click.transform;
        handle.Home = root.localPosition;
        handle.HomeTurn = root.localRotation;
        handle.Box = click.GetComponent<BoxCollider>();
        handle.Body = root.Find("Body");
        if (handle.Body != null)
        {
            handle.BodyHome = handle.Body.localPosition;
            handle.BodyFoot = Foot(handle.Body);
        }
        Transform window = handle.Body != null ? handle.Body.Find("Window") : null;
        handle.Window = window != null ? window.GetComponent<Renderer>() : null;
        Transform wheels = root.Find("Wheels");
        if (wheels != null)
        {
            handle.Wheels = new[] { wheels.Find("Day"), wheels.Find("Month"), wheels.Find("Year") };
            handle.WheelBase = new Quaternion[3];
            handle.WheelAngle = new Spring[3];
            for (int i = 0; i < 3; i++)
                handle.WheelBase[i] = handle.Wheels[i] != null ? handle.Wheels[i].localRotation : Quaternion.identity;
        }
        Transform button = root.Find("Button");
        handle.Reink = button != null ? button.GetComponent<Clickable>() : null;
        if (handle.Reink != null)
            handle.Reink.onClick.AddListener(() => Reink(handle));
        click.DeadClick = PressDead;
        if (handle.Reink != null)
            handle.Reink.DeadClick = PressDead;
        handle.Drag = click.GetComponent<DeskDraggable>();
        if (handle.Drag != null)
        {
            handle.Drag.Init(surface, config != null ? config.stampHover : 0f, die, Aim);
            handle.Drag.Bound = at => at + Up * RiseOver(handle, at + Up * (config != null ? config.stampHover : 0f), true); // carried over the rack, it keeps over the rack and the other dater (V4)
            handle.Drag.DragBegan += _ => PickUp(handle);
            handle.Drag.DragEnded += (_, _) => LetGo(handle);
            handle.Drag.DragCancelled += _ => PutBack(handle);
        }
        return handle;
    }

    /// <summary>The lowest point of <paramref name="body"/>'s meshes in its own space (0 without any).</summary>
    private static float Foot(Transform body)
    {
        float foot = float.MaxValue;
        foreach (MeshFilter mesh in body.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mesh.sharedMesh == null || mesh.GetComponent<TMP_Text>() != null)
                continue;
            Bounds b = mesh.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                foot = Mathf.Min(foot, body.InverseTransformPoint(mesh.transform.TransformPoint(corner)).y);
            }
        }
        return foot == float.MaxValue ? 0f : foot;
    }

    private void OnDestroy()
    {
        CultureThemeService.LabelsChanged -= PrintPlateWords;
        if (deskView != null)
            deskView.Changed -= ShowTab;
        if (_thunk != null)
            Destroy(_thunk);
        if (_shadowMesh != null)
            Destroy(_shadowMesh);
        foreach (Handle handle in _handles)
        {
            if (handle.WindowPrint != null)
                Destroy(handle.WindowPrint);
            foreach (Texture2D band in handle.Bands)
                if (band != null)
                    Destroy(band);
        }
    }

    /// <summary>
    /// Lays the rack on <paramref name="bay"/> of the desk's plan (the office
    /// binder, once the desk is bound; DeskLayoutSettings.stampRack: its home
    /// off the paper mat): at DeskConfigSO.stampDrawerScale, facing the chair,
    /// its box standing on the desk, its contact shadow under it.
    /// </summary>
    public void Lay(DeskFrame frame, DeskBay bay)
    {
        if (rack == null || config == null || !frame.Place(rack, bay, 0f))
            return;
        rack.localScale = Vector3.one * config.stampDrawerScale;
        rack.position -= Vector3.up * Underside();
        _laidAt = rack.position;
        _laidNear = -frame.Forward; // the desk's way toward the chair (the rack itself is turned by its bay's yaw)
        _laid = true;
        rack.gameObject.SetActive(true);
        LayShadow();
    }

    /// <summary>
    /// The painted desk's daters (desk v3; DESK-HOMES' install, the office
    /// binder): the dater <paramref name="kind"/> stands at
    /// <paramref name="position"/> turned <paramref name="rotation"/> under
    /// <paramref name="parent"/> (the rack), out of the brass drawer's
    /// cradle, so the drawer's fold no longer turns it (the painted rack holds
    /// its daters upright all the time, as the built rack does; its cradle
    /// still locks before it takes input), and its place in the rack is
    /// there from now on (a stroke and the way back end there). Works before
    /// and after this tray's Awake. Returns the dater's root (its click box,
    /// pivot at its foot), or null without that dater.
    /// </summary>
    public Transform StandDater(DeskStamp kind, Transform parent, Vector3 position, Quaternion rotation)
    {
        Clickable click = kind == DeskStamp.Approved ? approvedStamp : kind == DeskStamp.Denied ? deniedStamp : null;
        if (click == null || parent == null)
            return null;
        Transform root = click.transform;
        root.SetParent(parent, true);
        root.SetPositionAndRotation(position, rotation);
        foreach (Handle handle in _handles)
            if (handle.Click == click)
            {
                handle.Returning = false;
                handle.Home = root.localPosition;
            }
        return root;
    }

    /// <summary>The painted label's width over its face's width, its height over its width, its largest height over the face's height, the word's lift off the face (metres), the word's share of the label and the height stretch of its word (a condensed engraving: the word is as wide as the label lets it be, so only a taller letter reads larger) and the share of the face's width that the label's centre sits toward the dater's handle end (the painted barrel's blank cream label, measured in Saleh's recording of 2026-11-30, frames f_000 and f_030).</summary>
    private const float PlateWidthShare = 0.7f, PlateAspect = 0.4f, PlateDepthShare = 0.6f, PlateThickness = 0.0002f, PlateTextShare = 0.96f, PlateCondense = 1.25f, PlateShift = 0.12f;

    /// <summary>
    /// Prints the verdict word on the dater <paramref name="kind"/> (D63; Saleh:
    /// the stamps carry their words, and a label is part of the object, never a
    /// UI overlay; 2026-11-30: "terrible ui", so no plate of its own): the word
    /// in the verdict's ink and the daters' own font, on the painted barrel's
    /// blank label, on the face of its painted look <paramref name="look"/>
    /// that looks most toward the chair's eye (<paramref name="facing"/>: the
    /// readouts' lean). It rides the painted look itself (MachineSlideIn moves
    /// that look, not the dater's root: its hover lift, tip and squash), so the
    /// word moves, tilts and lights with the dater at rest, in the hand and
    /// on the way back; it has no click box and is no old part of the painted
    /// desk (its name's "StandIn_" prefix). Does nothing without the dater,
    /// its look or the font.
    /// </summary>
    public void WearWord(DeskStamp kind, Renderer[] look, Quaternion facing)
    {
        Clickable click = kind == DeskStamp.Approved ? approvedStamp : kind == DeskStamp.Denied ? deniedStamp : null;
        if (click == null || look == null || look.Length == 0 || daterFont == null)
            return;
        Transform root = click.transform;
        bool any = false;
        Bounds b = default; // the look's bounds in the dater's own space, so the plate keeps to its faces however the dater stands
        foreach (Renderer r in look)
        {
            Bounds lb = r.localBounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = root.InverseTransformPoint(r.transform.TransformPoint(new Vector3((i & 1) == 0 ? lb.min.x : lb.max.x, (i & 2) == 0 ? lb.min.y : lb.max.y, (i & 4) == 0 ? lb.min.z : lb.max.z)));
                if (!any)
                    b = new Bounds(corner, Vector3.zero);
                else
                    b.Encapsulate(corner);
                any = true;
            }
        }
        Vector3 view = facing * Vector3.back, normal = Vector3.up; // the line's text faces up and toward the chair: the plate takes the dater's own face that looks most that way
        foreach (Vector3 axis in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            if (Vector3.Dot(root.TransformDirection(axis), view) > Vector3.Dot(root.TransformDirection(normal), view))
                normal = axis;
        Vector3 normalWorld = root.TransformDirection(normal).normalized;
        Vector3 upWorld = Vector3.ProjectOnPlane(facing * Vector3.up, normalWorld);
        if (upWorld.sqrMagnitude < 1e-6f)
            upWorld = Vector3.ProjectOnPlane(Vector3.up, normalWorld);
        Quaternion turn = Quaternion.LookRotation(-normalWorld, upWorld.normalized); // flush on the face, its words reading from the chair
        Vector3 scale = root.lossyScale;
        float Span(Vector3 along) // the look's extent (metres) along a world direction
        {
            Vector3 l = root.InverseTransformDirection(along);
            return Mathf.Abs(l.x) * b.size.x * scale.x + Mathf.Abs(l.y) * b.size.y * scale.y + Mathf.Abs(l.z) * b.size.z * scale.z;
        }
        float width = Span(turn * Vector3.right) * PlateWidthShare, height = Mathf.Min(width * PlateAspect, Span(turn * Vector3.up) * PlateDepthShare);
        bool approved = kind == DeskStamp.Approved;

        var holder = new GameObject("StandIn_WordPlate").transform;
        holder.SetParent(root, false);
        holder.gameObject.layer = root.gameObject.layer;
        holder.SetPositionAndRotation(root.TransformPoint(b.center + Vector3.Scale(normal, b.extents)) - turn * Vector3.right * (Span(turn * Vector3.right) * PlateShift), turn);
        holder.localScale = new Vector3(1f / Mathf.Max(1e-6f, scale.x), 1f / Mathf.Max(1e-6f, scale.y), 1f / Mathf.Max(1e-6f, scale.z));

        var word = new GameObject("Word").AddComponent<TextMeshPro>();
        word.transform.SetParent(holder, false);
        word.gameObject.layer = holder.gameObject.layer;
        _plateWords.Add((word, approved));
        word.font = UiText.PaperFace(daterFont);
        word.text = Word(approved);
        word.color = Ink(approved);
        word.alignment = TextAlignmentOptions.Midline;
        word.enableWordWrapping = false;
        word.margin = Vector4.zero;
        word.enableAutoSizing = true;
        word.fontSizeMin = 0.01f;
        word.fontSizeMax = height * PlateTextShare / PlateCondense / 0.1f; // PaintedReadout.EmPerFontSize: a font size of 1 is an em of 0.1 m
        word.rectTransform.sizeDelta = new Vector2(width * PlateTextShare, height * PlateTextShare / PlateCondense);
        word.transform.localScale = new Vector3(1f, PlateCondense, 1f); // taller than wide, within the same plate
        word.rectTransform.localPosition = new Vector3(0f, 0f, -PlateThickness); // printed on the painted label
        word.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        holder.SetParent(look[0].transform, true); // one object with the painted look: its lift, tip and squash (V4)
    }

    /// <summary>
    /// The daters' words keep off a lifted paper's print (documents-27), and
    /// only where its screen box lies over them (gp-stamp-faces fault 6: a word
    /// beside the lifted paper stays; lost by a merge, V4). The carried
    /// dater's word stays with its dater. Each word eases over the lift's own
    /// seconds, so it never pops (USE-PAPERS).
    /// </summary>
    private void KeepWordsOffLiftedPaper(float dt)
    {
        bool lifted = DeskDocument.TryReadBox(out Rect box);
        Camera cam = Camera.main;
        float seconds = UiMotion.Amount.Still || config == null ? 0f : config.readClose.seconds;
        foreach ((TextMeshPro word, bool _) in _plateWords)
        {
            if (word == null)
                continue;
            bool covered = lifted && (_carried == null || !word.transform.IsChildOf(_carried.Click.transform));
            if (covered && cam != null)
            {
                Bounds wb = word.GetComponent<MeshRenderer>().bounds;
                Rect on = Rect.MinMaxRect(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = cam.WorldToScreenPoint(wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)));
                    on = Rect.MinMaxRect(Mathf.Min(on.xMin, p.x), Mathf.Min(on.yMin, p.y), Mathf.Max(on.xMax, p.x), Mathf.Max(on.yMax, p.y));
                }
                covered = box.Overlaps(on);
            }
            float goal = covered ? 0f : 1f;
            if (word.alpha != goal)
                word.alpha = seconds > 0f ? Mathf.MoveTowards(word.alpha, goal, dt / seconds) : goal;
        }
    }

    /// <summary>The meshes of the rack's box: the drawer's Tray part or, for the built rack, every part (<paramref name="withoutDaters"/>: none of a dater's, wherever it is).</summary>
    private IEnumerable<MeshFilter> BoxMeshes(bool withoutDaters)
    {
        Transform box = drawer != null ? drawer.transform.Find("Tray") : null;
        foreach (MeshFilter mesh in (box != null ? box : rack).GetComponentsInChildren<MeshFilter>(true))
            if (mesh.sharedMesh != null && mesh.GetComponent<TMP_Text>() == null && mesh != contactShadow && !(withoutDaters && OfADater(mesh.transform)))
                yield return mesh;
    }

    /// <summary>True when <paramref name="part"/> belongs to a dater (its click box's root or below).</summary>
    private bool OfADater(Transform part)
    {
        foreach (Handle handle in _handles)
            if (handle.Click != null && part.IsChildOf(handle.Click.transform))
                return true;
        return false;
    }

    /// <summary>The rack's box's bounds in the rack's own space (its meshes' corners; <paramref name="withoutDaters"/>: the daters' own left out), and false without any.</summary>
    private bool BoxBounds(out Bounds bounds, bool withoutDaters = false)
    {
        bounds = default;
        bool any = false;
        foreach (MeshFilter mesh in BoxMeshes(withoutDaters))
        {
            Bounds b = mesh.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 local = rack.InverseTransformPoint(mesh.transform.TransformPoint(corner));
                if (!any)
                    bounds = new Bounds(local, Vector3.zero);
                else
                    bounds.Encapsulate(local);
                any = true;
            }
        }
        return any;
    }

    /// <summary>How far below the rack's origin its box reaches (metres, as laid), from the meshes' own bounds.</summary>
    private float Underside() => BoxBounds(out Bounds b) ? b.min.y * rack.lossyScale.y : 0f;

    /// <summary>
    /// The rack's contact shadow (BUG-16a: the rack floated): the papers'
    /// drawn shadow (PaperDepth.Shadow, the cel kit's ink, DeskConfigSO's
    /// shadow spread, lean and darkness) under the box's footprint, on the
    /// desk; nothing without a shadow or a box.
    /// </summary>
    private void LayShadow()
    {
        if (contactShadow == null || !BoxBounds(out Bounds box))
            return;
        Transform t = contactShadow.transform;
        float scale = Mathf.Max(1e-4f, rack.lossyScale.x);
        t.localPosition = new Vector3(box.center.x, box.min.y + ShadowLift / scale, box.center.z);
        t.localRotation = Quaternion.Euler(90f, 0f, 0f); // the face's x along the rack's right, its y away from the chair, its z down
        t.localScale = new Vector3(box.size.x, box.size.z, 1f);
        var outline = new List<(float x, float y)> { (-0.5f, -0.5f), (0.5f, -0.5f), (0.5f, 0.5f), (-0.5f, 0.5f) };
        DepthMesh shape = PaperDepth.Shadow(outline, box.size.x * scale, box.size.z * scale, 0f, config.shadowSpread,
                                            config.shadowOffset * PaperDepth.LeanRight, -config.shadowOffset * PaperDepth.LeanNear, config.shadowAlpha);
        _shadowMesh ??= new Mesh { name = "RackShadow" };
        _shadowMesh.Clear();
        _shadowMesh.SetVertices(shape.Vertices.ConvertAll(v => new Vector3(v.x, v.y, v.z)));
        _shadowMesh.SetColors(shape.Colours.ConvertAll(c => new Color(c.R, c.G, c.B, c.A)));
        _shadowMesh.SetTriangles(shape.Triangles, 0);
        _shadowMesh.RecalculateBounds();
        contactShadow.sharedMesh = _shadowMesh;
        contactShadow.gameObject.SetActive(true);
    }

    /// <summary>
    /// A new day at the desk (InvestigationUIController with the day's
    /// registry): today's date from the agency's calendar on shift day
    /// <paramref name="day"/> and the clerk's id (BY: TMW-773) for the
    /// prints; the pads fresh; the wheels back on yesterday's date until the
    /// day's first pick-up rolls them; each top window shows today's print.
    /// </summary>
    public void SetDay(AgencyContent agency, int day)
    {
        _day = day;
        _dated = agency != null && AgencyCalendar.TryToday(agency.firstDate, day, out _today);
        _dateText = _dated ? AgencyCalendar.Write(_today).ToUpperInvariant() : string.Empty;
        string clerk = agency != null && agency.clerk != null ? agency.clerk.citizenId : string.Empty;
        _byLine = UiText.Format("stamp.dater.by", clerk);
        foreach (Handle handle in _handles)
        {
            handle.Prints = 0;
            handle.Rolled = false;
            handle.Clicks.Clear();
            if (_dated)
            {
                WheelSetting shown = DaterWheels.Notches(DaterWheels.Shown(_today));
                SetWheel(handle, 0, shown.Day, DaterWheels.DayNotches);
                SetWheel(handle, 1, shown.Month, DaterWheels.MonthNotches);
                SetWheel(handle, 2, shown.Year, DaterWheels.YearNotches);
                PaintBands(handle, _today.Year);
            }
            ShowWindow(handle);
        }
    }

    /// <summary>A fresh print of the APPROVED (<paramref name="approved"/>) or the DENIED dater at the pad's full density: the verdict's ink on papers leaving unstamped (DeskDocument.ShowVerdict; the paper owns it).</summary>
    public Texture2D Impression(bool approved) =>
        DaterImpressionArt.Paint(Word(approved), approved, Ink(approved), _dateText, _byLine, daterFont, 1f, _day * 977 + _presses++);

    /// <summary>
    /// The grey tab, TAB (Papers, Please's TAB; the rack is fixed, Saleh's
    /// D4): takes the player to the reading view and the daters lift in their
    /// cradles to answer; from the reading view, back to the office view.
    /// Nothing while the daters take no input. (That the reading view frames
    /// the rack is CAM's LensFit, requested; until it does, the tab's label
    /// is its owner's to change: docs/pending/STAMP.md.)
    /// </summary>
    public void ToggleRack()
    {
        Deselect();
        if (!_live || deskView == null)
            return;
        CancelCarry();
        if (deskView.IsOn && deskView.RackFraming)
            deskView.Return();
        else
        {
            deskView.ShowRack(); // D81: from the office view it tilts in on the rack; from the mat framing it pans to the rack (the drawer opens with the view: MoveDrawer)
            Present();
        }
    }

    /// <summary>The daters' answer to the tab: each usable one lifts in its cradle and settles (a kick of its hover lift; nothing under Reduced Motion).</summary>
    private void Present()
    {
        MotionKnobs knobs = UiMotion.Knobs;
        MotionAmount amount = UiMotion.Amount;
        if (amount.Still)
            return;
        foreach (Handle handle in _handles)
            if (Standing(handle))
                handle.Lift.Kick(knobs.Get(MotionFeel.Balanced).KickFor(amount.Share));
    }

    /// <summary>A click on a dater that does not act (the office view): the same ask as a click on the mat, here the rack framing where the daters stand whole (DeskTools.Press; nothing while no paper is on the desk).</summary>
    private void PressDead()
    {
        if (!DeskViewRules.DeadPressAsksRack(_live, _acts) || deskView == null)
            return;
        _deadHold = true; // the press that asked for the view carries no dater until it is let go
        deskView.ShowRack();
        Show();
    }

    /// <summary>True from a press on a dater that did not act until the button is let go (PressDead): the daters take no drag meanwhile.</summary>
    private bool _deadHold;

    /// <summary>Drops a carried dater back into the rack without a press (a right-click or Esc mid-drag: ControlRules.BackOut's CancelDrag); false when none is carried.</summary>
    public bool CancelCarry()
    {
        if (_carried == null)
            return false;
        _carried.Drag.Cancel();
        return true;
    }

    /// <summary>Lets the daters take input (<paramref name="live"/>: BoothRules.StampsLive; false drops a carried dater back; <paramref name="toolsLive"/>: BoothRules.ToolsLive, the daters act in the desk view only and a press on one in the office view takes the rack framing) and shows the grey tab (<paramref name="shown"/>: BoothRules.PropsLive; in the office view only).</summary>
    public void SetLive(bool live, bool shown, bool toolsLive = true)
    {
        _live = live;
        _acts = DeskViewRules.DatersAct(live, toolsLive);
        _tabShown = shown;
        if (!_acts)
            CancelCarry();
        ShowTab();
        Show();
    }

    /// <summary>The grey tab: shown while BoothRules.PropsLive in the office view (the reading view shows the rack itself), clickable while the daters are live.</summary>
    private void ShowTab()
    {
        if (tab == null)
            return;
        bool shown = _tabShown && (deskView == null || !deskView.IsOn);
        if (tab.gameObject.activeSelf != shown)
            tab.gameObject.SetActive(shown);
        tab.interactable = _live;
    }

    /// <summary>The STAMPS tab's rectangle (OfficeControls clones its plate for the INSPECT plate), or null without a tab.</summary>
    public RectTransform TabRect => tab != null ? (RectTransform)tab.transform : null;

    /// <summary>The paper that takes the verdict (-1: none, nobody here).</summary>
    public int Passport => _passport;

    /// <summary>A new traveller (DeskController): <paramref name="passport"/> is the paper that takes the verdict (the first paper handed over; -1: none, nobody here). No verdict yet (a print still owed lands first, on the paper it was pressed on); the daters stand up for it (or fold down with none).</summary>
    public void BeginCase(int passport)
    {
        SettleInk();
        _passport = passport;
        _noteKey = null;
        _flow.BeginCase(passport >= 0);
        Raise();
    }

    /// <summary>The decision (DeskController): no passport, no verdict, nobody here.</summary>
    public void EndCase() => BeginCase(-1);

    /// <summary>
    /// The papers handed back with the passport's verdict (a paper dropped on
    /// the counter once the passport is stamped: DeskController): that is the
    /// decision (Saleh 2026-10-07: "no lever, no extra commit step", Papers,
    /// Please's way). A print still owed lands on the passport first, so it
    /// leaves with the verdict's ink. The view lifts to the hall and the
    /// verdict is committed (Decided): an APPROVED passport spins the
    /// traveller's portal up (portal_through and a hit; the hall's ring
    /// flares as they leave through it), a DENIED one sends them back the way
    /// they came. False (nothing done) without a verdict or once handed back.
    /// </summary>
    public bool HandBack()
    {
        if (!_flow.HandBack())
            return false;
        CancelCarry();
        SettleInk();
        Sounds.Play(SoundCues.PaperSlide);
        if (deskView != null)
            deskView.Return();
        DeskStamp verdict = _flow.Verdict;
        if (verdict == DeskStamp.Approved)
        {
            CueSounds.Play(SoundCues.PortalThrough, sound);
            FeelDirector.Hit(UiMotion.Knobs.approveHit);
        }
        Commit(verdict);
        return true;
    }

    /// <summary>Commits <paramref name="verdict"/> (StampFlow.Commit: the hand-back an APPROVED or a DENIED passport, the DETAIN button any traveller at any time, stamp or not): Decided; false (nothing done) otherwise.</summary>
    public bool Commit(DeskStamp verdict)
    {
        if (!_flow.Commit(verdict))
            return false;
        CancelCarry();
        Decided?.Invoke(verdict);
        return true;
    }

    /// <summary>Shows the note <paramref name="key"/> (a UI string) on the hint's plate for DeskConfigSO.stampNoteSeconds (DeskController: a paper bounced off the counter, "Stamp the passport first").</summary>
    public void Note(string key)
    {
        _noteKey = key;
        _noteUntil = UiMotion.Now + (config != null ? config.stampNoteSeconds : 2.5f);
        Show();
    }

    /// <summary>
    /// Presses <paramref name="handle"/>, let go after a drag, on what the
    /// player sees under it (ThingUnder: the top-most document or the
    /// rulebook along the pointer's ray, a folder's edge passed over for the
    /// paper under it): StampFlow decides; an accepted press owes its print
    /// and strokes the dater onto the passport (the print lands as it
    /// bottoms out); a refused one thunks, bounces the dater off the paper
    /// and says why; over the bare desk (BareDeskUnder) the die thumps the
    /// wood; over anything else (the rack, a machine, a prop) it does not
    /// stroke and goes back.
    /// </summary>
    private void Press(Handle handle)
    {
        Deselect();
        if (!_live || handle.Click == null || handle.Stroke != Stroke.None)
        {
            Return(handle);
            return;
        }
        Roll(handle);
        Component under = ThingUnder(handle.Die, out Vector3 point);
        var paper = under as DeskDocument;
        LastPress = _flow.Press(handle.Kind, under != null, paper != null && paper.Index == _passport);
        if (LastPress == StampPress.Nothing)
        {
            if (BareDeskUnder(handle, out Vector3 floor))
            {
                LastPressPoint = floor;
                BeginStroke(handle, floor, true);
            }
            else
            {
                // Over the rack, a machine or a prop: a stroke to the desk's plane would go down through it, so none; the dater just goes back.
                LastPressPoint = handle.Die != null ? handle.Die.position : point;
                Return(handle);
            }
        }
        else if (LastPress == StampPress.Stamped)
        {
            LastPressPoint = point;
            handle.PrintOn = paper;
            handle.PrintAt = paper.PagePoint(point);
            handle.Ink.Owe();
            BeginStroke(handle, point, false);
        }
        else
        {
            LastPressPoint = point;
            Note(LastPress == StampPress.NotPassport ? "stamp.refused.notPassport" : "stamp.refused.already");
            if (!Sounds.Play(SoundCues.UiError))
                Play(_thunk, 1f);
            MotionKnobs knobs = UiMotion.Knobs;
            MotionAmount amount = UiMotion.Amount;
            if (!amount.Still)
                handle.Sway.Kick(knobs.Get(knobs.refuseFeel).KickFor(Bounce * amount.Share));
            Return(handle);
        }
        Raise();
    }

    /// <summary>
    /// A stroke begins where the dater is, onto <paramref name="surface"/>
    /// (a world point on what it meets; <paramref name="miss"/>: the bare
    /// desk): the press clack, a short rise (stampLift over
    /// stampRiseSeconds), then the drop exactly onto that surface and the
    /// sink on the Dater spring (a cut under Reduced Motion). The dater takes
    /// no input until it is done.
    /// </summary>
    private void BeginStroke(Handle handle, Vector3 surface, bool miss)
    {
        MotionKnobs knobs = UiMotion.Knobs;
        handle.Returning = false;
        handle.Miss = miss;
        handle.PressedAt = handle.Click.transform.localPosition;
        handle.Drop = StampTarget.StrokeDrop(handle.Die != null ? Height(handle.Die.position) : 0f, Height(surface));
        handle.Contact = false;
        handle.Depth.Snap(0f);
        handle.RiseFrom = UiMotion.Now;
        handle.Stroke = Stroke.Rise;
        if (UiMotion.Amount.Still || knobs.stampRiseSeconds <= 0f)
            Slam(handle);
        _presses++;
        Play(handle.Kind == DeskStamp.Approved ? approvedPress : deniedPress, Pitch());
        Show();
    }

    /// <summary>The rise is over: the dater slams from the top of it down onto the surface and its body sinks (the Dater spring; a cut under Reduced Motion).</summary>
    private void Slam(Handle handle)
    {
        MotionKnobs knobs = UiMotion.Knobs;
        handle.Stroke = Stroke.Down;
        bool still = UiMotion.Amount.Still;
        handle.Depth.Snap(still ? 0f : -knobs.stampLift);
        handle.Depth.Target = handle.Drop + knobs.daterCompress;
        if (still)
            handle.Depth.Snap(handle.Depth.Target);
    }

    /// <summary>
    /// The stroke bottomed out: on the passport the owed impression lands
    /// (its ink the pad's, DaterInk), the body squashes and the hit comes; on
    /// the bare desk the wood's thump (stamp_miss), no print, and the die
    /// rebounds at once: the B4 bounce (6 mm, Elastic) as it springs up.
    /// </summary>
    private void Bottom(Handle handle)
    {
        handle.Contact = true;
        handle.ContactAt = UiMotion.Now;
        MotionKnobs knobs = UiMotion.Knobs;
        MotionAmount amount = UiMotion.Amount;
        if (handle.Miss)
        {
            if (!Sounds.Play(SoundCues.StampMiss))
                Play(_thunk, MissPitch);
            if (!amount.Still)
                handle.Sway.Kick(knobs.Get(knobs.refuseFeel).KickFor(Bounce * amount.Share));
            Release(handle);
            return;
        }
        PrintOwed(handle);
        // The squash is stepped on the body: a dater without one (art missing the contract's Body) gets none, so IsMoving never waits on it.
        if (!amount.Still && handle.Body != null)
            handle.Squash.Kick(knobs.Get(knobs.stampFeel).KickFor(amount.Share));
        FeelDirector.Punch(FeelHit.Stamp);
    }

    /// <summary>The print <paramref name="handle"/>'s stroke owes lands now, once (StampInk), on the paper it was pressed on.</summary>
    private void PrintOwed(Handle handle)
    {
        DeskDocument paper = handle.PrintOn;
        handle.PrintOn = null;
        if (!handle.Ink.Land() || paper == null)
            return;
        bool approved = handle.Kind == DeskStamp.Approved;
        float density = config != null ? DaterInk.Print(handle.Prints, _day * 31 + (int)handle.Kind, config.daterInkFade, config.daterInkFloor, config.daterInkSpread) : 1f;
        int seed = _day * 977 + _presses * 13 + (int)handle.Kind;
        float twist = (DaterInk.Hash01(seed, 5, 5) * 2f - 1f) * PrintTwist;
        paper.Stamp(DaterImpressionArt.Paint(Word(approved), approved, Ink(approved), _dateText, _byLine, daterFont, density, seed), handle.PrintAt, twist);
        handle.Prints++;
    }

    /// <summary>Every print still owed lands now (the papers are handed back, or the case changes): the ink always matches the recorded verdict.</summary>
    private void SettleInk()
    {
        foreach (Handle handle in _handles)
            PrintOwed(handle);
    }

    /// <summary>The stroke comes back up: the release clack, the body springing past its rest and the handle's follow-through wobble (a cut under Reduced Motion).</summary>
    private void Release(Handle handle)
    {
        if (handle.Stroke != Stroke.Down)
            return;
        handle.Stroke = Stroke.Up;
        handle.Depth.Target = 0f;
        MotionAmount amount = UiMotion.Amount;
        if (amount.Still)
            handle.Depth.Snap(0f);
        else if (!handle.Miss)
            handle.Wobble.Kick(UiMotion.Knobs.Get(UiMotion.Knobs.daterReleaseFeel).KickFor(WobbleDegrees * amount.Share));
        Play(handle.Kind == DeskStamp.Approved ? approvedRelease : deniedRelease, Pitch());
    }

    /// <summary>A dater's drag begins: it is carried (its drag is the desk's hold, DeskDraggable; it stands straight, its lift and tip let go); the first touch of the day rolls its wheels.</summary>
    private void PickUp(Handle handle)
    {
        Deselect();
        Roll(handle);
        EndStroke(handle);
        handle.Returning = false;
        handle.Lift.Snap(0f);
        handle.Tip.Snap(0f);
        handle.Seat.Snap(0f);
        handle.Wobble.Snap(0f);
        handle.Click.transform.localRotation = handle.HomeTurn;
        _carried = handle;
        _aimed = false;
        Sounds.Play(SoundCues.StampLift);
        Show();
    }

    /// <summary>A carried dater let go: it strokes there (down and straight up), then goes back to the rack.</summary>
    private void LetGo(Handle handle)
    {
        if (_carried == handle)
            _carried = null;
        Press(handle);
        Show();
    }

    /// <summary>A carried dater's drag cut short (a right-click or Esc, the hold cancelled, the daters' input taken away): it goes back to the rack without a press.</summary>
    private void PutBack(Handle handle)
    {
        if (_carried == handle)
            _carried = null;
        Return(handle);
        Show();
    }

    /// <summary>The side button: the pad re-inked (full again) with a squish.</summary>
    private void Reink(Handle handle)
    {
        if (!_live)
            return;
        handle.Prints = 0;
        CueSounds.Play(SoundCues.DaterReink, sound);
    }

    /// <summary>The day's first touch of a dater: its wheels roll from yesterday to today, one queued click per notch (day, then month, then year).</summary>
    private void Roll(Handle handle)
    {
        if (handle.Rolled || !_dated)
            return;
        handle.Rolled = true;
        WheelSetting steps = DaterWheels.Steps(DaterWheels.Shown(_today), _today);
        for (int i = 0; i < steps.Day; i++)
            handle.Clicks.Enqueue(0);
        for (int i = 0; i < steps.Month; i++)
            handle.Clicks.Enqueue(1);
        for (int i = 0; i < steps.Year; i++)
            handle.Clicks.Enqueue(2);
        handle.NextClick = UiMotion.Now;
    }

    /// <summary>Turns wheel <paramref name="wheel"/> of <paramref name="handle"/> at once to notch <paramref name="notch"/> of <paramref name="notches"/>.</summary>
    private void SetWheel(Handle handle, int wheel, int notch, int notches)
    {
        if (wheel >= handle.WheelAngle.Length)
            return;
        handle.WheelAngle[wheel].Snap(wheelFacing + notch * 360f / notches);
        ApplyWheel(handle, wheel);
    }

    private static void ApplyWheel(Handle handle, int wheel)
    {
        Transform t = handle.Wheels[wheel];
        if (t != null)
            t.localRotation = handle.WheelBase[wheel] * Quaternion.Euler(0f, handle.WheelAngle[wheel].Value, 0f);
    }

    /// <summary>The wheels' rubber bands: each notch's label (DaterWheels.Labels) in the date's face, light on dark rubber, for the decade of <paramref name="year"/>.</summary>
    private void PaintBands(Handle handle, int year)
    {
        for (int w = 0; w < handle.Wheels.Length; w++)
        {
            Transform band = handle.Wheels[w] != null ? handle.Wheels[w].Find("Band") : null;
            Renderer r = band != null ? band.GetComponent<Renderer>() : null;
            if (r == null)
                continue;
            if (handle.Bands[w] != null)
                Destroy(handle.Bands[w]);
            handle.Bands[w] = DaterImpressionArt.Band(DaterWheels.Labels(w, year), daterFont, new Color32(36, 34, 36, 255), new Color32(214, 208, 196, 255));
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetTexture("_BaseMap", handle.Bands[w]);
            r.SetPropertyBlock(block);
        }
    }

    /// <summary>The top window's print: today's, clean (it shows the die).</summary>
    private void ShowWindow(Handle handle)
    {
        if (handle.Window == null)
            return;
        if (handle.WindowPrint != null)
            Destroy(handle.WindowPrint);
        handle.WindowPrint = DaterImpressionArt.Paint(Word(handle.Kind == DeskStamp.Approved), handle.Kind == DeskStamp.Approved, Ink(handle.Kind == DeskStamp.Approved), _dateText, _byLine, daterFont, 1f, 0, false);
        var block = new MaterialPropertyBlock();
        handle.Window.GetPropertyBlock(block);
        block.SetTexture("_BaseMap", handle.WindowPrint);
        handle.Window.SetPropertyBlock(block);
    }

    /// <summary>The verdict word the daters print (the papers' style's).</summary>
    private string Word(bool approved) => UiText.DocumentWord(style == null ? (approved ? "APPROVED" : "DENIED") : approved ? style.approvedStamp : style.deniedStamp);

    /// <summary>The verdict word's ink: APPROVED green, DENIED red (Saleh 2026-10-07: easy to tell apart).</summary>
    /// <summary>The verdict's ink, tinted by the leading culture's accent (StampInkTint; the plain ink with no leader).</summary>
    private static Color32 Ink(bool approved)
    {
        Color32 ink = approved ? DaterImpressionArt.ApprovedInk : DaterImpressionArt.DeniedInk;
        CultureThemeService culture = CultureThemeService.Instance;
        PaletteEntry lead = culture != null && culture.ActiveCultureId != null && culture.ActiveTheme != null ? culture.ActiveTheme.Get(ThemeRoleId.PrimaryAction) : null;
        if (lead == null || !lead.hasFill)
            return ink;
        (float r, float g, float b) t = StampInkTint.Apply(ink.r, ink.g, ink.b, lead.fill.r, lead.fill.g, lead.fill.b);
        return new Color32((byte)Mathf.RoundToInt(t.r), (byte)Mathf.RoundToInt(t.g), (byte)Mathf.RoundToInt(t.b), ink.a);
    }

    /// <summary>This press's pitch: 1 ± PitchSpread, a value of the press's number (no draw).</summary>
    private float Pitch() => 1f + (DaterInk.Hash01(_day, _presses, 9) * 2f - 1f) * PitchSpread;

    /// <summary>The desk's up (its plane's normal; the world's without a desk).</summary>
    private Vector3 Up => surface != null ? surface.transform.up : Vector3.up;

    /// <summary>How high <paramref name="world"/> is over the desk's plane (metres).</summary>
    private float Height(Vector3 world) => surface != null ? Vector3.Dot(world - surface.transform.position, surface.transform.up) : world.y;

    /// <summary>
    /// What the stamp lands on and where (BUG-40a): along the pointer's ray
    /// the carried dater last aimed by (the player's view of the spot its die
    /// hangs over; straight down from the die when there is none, or when the
    /// carry was clamped away from that spot), every document and the
    /// rulebook met, and StampTarget.Pick's choice among them: the top-most,
    /// a folder's edge passed over for the paper under it. Null over the bare
    /// desk.
    /// </summary>
    private Component ThingUnder(Transform die, out Vector3 point)
    {
        point = default;
        if (die == null)
            return null;
        Physics.SyncTransforms(); // a document or a dater moved this frame is where the ray looks for it
        var down = new Ray(die.position + Up * 0.001f, -Up);
        Component thing = _aimed ? Pick(_aimRay, AimLength, out point) : null;
        if (thing != null && Vector3.ProjectOnPlane(point - die.position, Up).magnitude <= AimSlack)
            return thing;
        return Pick(down, RayLength, out point);
    }

    /// <summary>
    /// True when a let-go that met no paper is over the bare desk (B4: the
    /// die thumps the wood), with <paramref name="floor"/> the point on the
    /// desk's plane straight under the die: nothing stands under the die's
    /// footprint (its dater's click box across, DieHalf without one) higher
    /// than DeskClear, neither the rack's box (StampTarget.Overlaps on its
    /// meshes' bounds; it has no collider), nor a machine's casing (the chip
    /// reader's and the scanner's IPaperDock.Casing: the reader's body has a
    /// collider only over its readout), nor any collider but the dater's own
    /// (a prop, the other dater). False without a die. DOC-HANDLE's
    /// DeskObstacles may replace these looks once it has a desk instance.
    /// </summary>
    private bool BareDeskUnder(Handle handle, out Vector3 floor)
    {
        floor = default;
        if (handle.Die == null)
            return false;
        Vector3 up = Up;
        float dieHeight = Height(handle.Die.position);
        floor = handle.Die.position - up * dieHeight;
        float half = FootprintHalf(handle);
        if (rack != null && BoxBounds(out Bounds box, true))
        {
            Vector3 local = rack.InverseTransformPoint(floor);
            float scale = Mathf.Max(1e-4f, Mathf.Abs(rack.lossyScale.x));
            if (StampTarget.Overlaps(local.x, local.z, half / scale, box.min.x, box.max.x, box.min.z, box.max.z))
                return false;
        }
        foreach (IPaperDock machine in Machines())
        {
            MachineBox casing = machine.Casing;
            if (Height(new Vector3(floor.x, casing.Top, floor.z)) > DeskClear && casing.Over(floor.x, floor.z, half))
                return false;
        }
        float column = dieHeight - DeskClear;
        if (column <= 0f)
            return true;
        Quaternion turn = surface != null ? surface.transform.rotation : Quaternion.identity;
        int n = Physics.OverlapBoxNonAlloc(floor + up * (DeskClear + column / 2f), new Vector3(half, column / 2f, half), _standing, turn, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        Transform own = handle.Click != null ? handle.Click.transform : null;
        for (int i = 0; i < n; i++)
            if (own == null || !_standing[i].transform.IsChildOf(own))
                return false;
        return true;
    }

    /// <summary>How far a dater's foot keeps over the rack and the other dater it passes (metres), and the last share of its way back over which it comes down onto its own place (V4).</summary>
    private const float RackClear = 0.005f, HomeSettle = 0.3f;

    /// <summary>How far <paramref name="handle"/>, its origin at <paramref name="origin"/>, rises to keep its foot over the other daters at home and, with <paramref name="rackToo"/>, over the rack's box (StampTarget.Rise; V4: its path never crosses them).</summary>
    private float RiseOver(Handle handle, Vector3 origin, bool rackToo)
    {
        if (rack == null || handle.Box == null)
            return 0f;
        Transform root = handle.Click.transform;
        Footing(new Bounds(handle.Box.center, handle.Box.size), handle.Box.transform, out Rect mine, out float low, out _);
        mine.position += Plan(origin) - Plan(root.position); // its footprint where the origin goes
        float foot = low + Height(origin) - Height(root.position), blend = FootprintHalf(handle), rise = 0f;
        if (rackToo && BoxBounds(out Bounds box, true))
            rise = Over(box, rack, mine, blend, foot);
        foreach (Handle other in _handles)
            if (other != handle && other != _carried && other.Box != null && other.Stroke == Stroke.None && !other.Returning)
                rise = Mathf.Max(rise, Over(new Bounds(other.Box.center, other.Box.size), other.Box.transform, mine, blend, foot));
        return rise;
    }

    /// <summary>The rise of a returning <paramref name="handle"/> at <paramref name="position"/>: over the rack's top until it settles onto its own place (StampTarget.HomeFloor), and over the other dater wherever it passes it.</summary>
    private float ReturnRise(Handle handle, Vector3 position)
    {
        float rise = RiseOver(handle, position, false);
        Transform root = handle.Click.transform;
        if (handle.Box == null || root.parent == null || !BoxBounds(out Bounds box, true))
            return rise;
        Footing(box, rack, out _, out _, out float top);
        Footing(new Bounds(handle.Box.center, handle.Box.size), handle.Box.transform, out _, out float low, out _);
        float below = Height(root.position) - low, home = Height(root.parent.TransformPoint(handle.Home)) - below;
        float floor = StampTarget.HomeFloor(handle.Back.Value, HomeSettle, Mathf.Max(top + RackClear, home), home);
        return Mathf.Max(rise, floor - (Height(position) - below));
    }

    /// <summary>The rise (StampTarget.Rise, eased over <paramref name="blend"/>) a footprint <paramref name="mine"/> (the desk's plan), its foot at <paramref name="foot"/>, takes to keep over the box <paramref name="b"/> of <paramref name="space"/>.</summary>
    private float Over(Bounds b, Transform space, Rect mine, float blend, float foot)
    {
        Footing(b, space, out Rect plan, out _, out float top);
        float dx = Mathf.Max(0f, Mathf.Max(plan.xMin - mine.xMax, mine.xMin - plan.xMax)), dz = Mathf.Max(0f, Mathf.Max(plan.yMin - mine.yMax, mine.yMin - plan.yMax));
        return StampTarget.Rise(Mathf.Sqrt(dx * dx + dz * dz), blend, top + RackClear - foot);
    }

    /// <summary>The box <paramref name="b"/> of <paramref name="space"/> on the desk: its footprint in the desk's plan, and its lowest and highest point over the desk (metres).</summary>
    private void Footing(Bounds b, Transform space, out Rect plan, out float low, out float top)
    {
        plan = Rect.MinMaxRect(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
        low = float.MaxValue;
        top = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = space.TransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
            Vector2 p = Plan(corner);
            plan = Rect.MinMaxRect(Mathf.Min(plan.xMin, p.x), Mathf.Min(plan.yMin, p.y), Mathf.Max(plan.xMax, p.x), Mathf.Max(plan.yMax, p.y));
            low = Mathf.Min(low, Height(corner));
            top = Mathf.Max(top, Height(corner));
        }
    }

    /// <summary>Where <paramref name="world"/> lies in the desk's plan (metres along the desk's right and forward).</summary>
    private Vector2 Plan(Vector3 world)
    {
        Transform t = surface != null ? surface.transform : null;
        Vector3 d = t != null ? world - t.position : world;
        return t != null ? new Vector2(Vector3.Dot(d, t.right), Vector3.Dot(d, t.forward)) : new Vector2(d.x, d.z);
    }

    /// <summary>The desk's machines standing on it now (the chip reader and the scanner, as IPaperDock), looked up at a let-go: a rare moment, and the day's upgrades bring machines and take them away, so no list is kept.</summary>
    private static IEnumerable<IPaperDock> Machines()
    {
        foreach (ChipReader reader in FindObjectsByType<ChipReader>(FindObjectsSortMode.None))
            if (reader.OnDesk)
                yield return reader;
        foreach (DeskScanner scanner in FindObjectsByType<DeskScanner>(FindObjectsSortMode.None))
            if (scanner.OnDesk)
                yield return scanner;
    }

    /// <summary>The half-width of <paramref name="handle"/>'s footprint on the desk (metres): its click box's wider side, or DieHalf without one.</summary>
    private static float FootprintHalf(Handle handle)
    {
        if (handle.Box == null)
            return DieHalf;
        Vector3 scale = handle.Box.transform.lossyScale;
        float half = 0.5f * Mathf.Max(Mathf.Abs(handle.Box.size.x * scale.x), Mathf.Abs(handle.Box.size.z * scale.z));
        return half > 1e-4f ? half : DieHalf;
    }

    /// <summary>The documents and the rulebook along <paramref name="ray"/> within <paramref name="length"/> (each by its nearest hit), and StampTarget.Pick's choice among them with where the ray met it; null when it meets neither.</summary>
    private Component Pick(Ray ray, float length, out Vector3 point)
    {
        point = default;
        _met.Clear();
        _candidates.Clear();
        int n = Physics.RaycastNonAlloc(ray, _hits, length, paperLayers, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            Component thing = _hits[i].collider.GetComponentInParent<DeskDocument>();
            if (thing == null)
                thing = _hits[i].collider.GetComponentInParent<DeskRulebook>();
            if (thing == null)
                continue;
            int at = -1;
            for (int m = 0; m < _met.Count && at < 0; m++)
                if (_met[m].thing == thing)
                    at = m;
            float distance = _hits[i].distance;
            if (at >= 0 && _candidates[at].Distance <= distance)
                continue;
            bool folder = thing is DeskRulebook;
            var candidate = new StampCandidate(distance, folder ? StampTargetKind.Folder : StampTargetKind.Document, folder ? EdgeDistance(thing, _hits[i].point) : float.MaxValue);
            if (at >= 0)
            {
                _met[at] = (thing, _hits[i].point);
                _candidates[at] = candidate;
            }
            else
            {
                _met.Add((thing, _hits[i].point));
                _candidates.Add(candidate);
            }
        }
        int pick = StampTarget.Pick(_candidates, folderEdge);
        if (pick < 0)
            return null;
        point = _met[pick].point;
        return _met[pick].thing;
    }

    /// <summary>How far inside <paramref name="thing"/>'s footprint on the desk (the box colliders under it, along its own right and the desk's matching forward) <paramref name="world"/> lies: metres to its nearest edge.</summary>
    private float EdgeDistance(Component thing, Vector3 world)
    {
        Vector3 up = Up;
        Vector3 across = Vector3.ProjectOnPlane(thing.transform.right, up);
        if (across.sqrMagnitude < 1e-8f)
            across = Vector3.ProjectOnPlane(thing.transform.forward, up);
        across.Normalize();
        Vector3 along = Vector3.Cross(across, up);
        float minA = float.MaxValue, maxA = float.MinValue, minB = float.MaxValue, maxB = float.MinValue;
        thing.GetComponentsInChildren(false, _boxes);
        foreach (BoxCollider box in _boxes)
        {
            if (!box.enabled)
                continue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 h = box.size * 0.5f;
                Vector3 corner = box.transform.TransformPoint(box.center + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z));
                float a = Vector3.Dot(corner, across), b = Vector3.Dot(corner, along);
                minA = Mathf.Min(minA, a);
                maxA = Mathf.Max(maxA, a);
                minB = Mathf.Min(minB, b);
                maxB = Mathf.Max(maxB, b);
            }
        }
        if (minA > maxA)
            return float.MaxValue;
        float pa = Vector3.Dot(world, across), pb = Vector3.Dot(world, along);
        return Mathf.Max(0f, Mathf.Min(Mathf.Min(pa - minA, maxA - pa), Mathf.Min(pb - minB, maxB - pb)));
    }

    /// <summary>A carried dater's aim (its drag's): where the pointer's <paramref name="ray"/> meets the top-most document or the rulebook (StampTarget.Pick), so the die goes straight above the spot the pointer shows on the paper; null over the bare desk (the drag uses the desk plane). The ray is kept: the press looks along it.</summary>
    private Vector3? Aim(Ray ray)
    {
        _aimRay = ray;
        _aimed = true;
        return Pick(ray, AimLength, out Vector3 point) != null ? point : (Vector3?)null;
    }

    /// <summary>True while the hint was last laid for a lifted paper (it hides then).</summary>
    private bool _hintLifted;

    /// <summary>Moves the cradles, each dater (the stroke, the bounce, the way back, its answer to the hand, the wheels) and lets a note go once its time is up.</summary>
    private void Update()
    {
        float dt = UiMotion.Delta(Time.unscaledDeltaTime);
        if (_deadHold && !(Mouse.current != null && Mouse.current.leftButton.isPressed))
        {
            _deadHold = false;
            Show();
        }
        MoveCradles(dt);
        if (DeskDocument.ReadLifted != _hintLifted)
        {
            _hintLifted = DeskDocument.ReadLifted;
            Show();
        }
        KeepWordsOffLiftedPaper(dt);
        Vector3? hand = Hand(out Ray pointer);
        foreach (Handle handle in _handles)
            Move(handle, dt, hand, pointer);
        if (_noteKey != null && UiMotion.Now >= _noteUntil)
        {
            _noteKey = null;
            Show();
        }
    }

    /// <summary>Where the hand is on the desk (the pointer on the desk's plane, through the main camera) and the pointer's ray; null without a mouse, a camera or a desk.</summary>
    private Vector3? Hand(out Ray pointer)
    {
        pointer = default;
        Mouse mouse = Mouse.current;
        Camera cam = Camera.main;
        if (mouse == null || cam == null || surface == null || !_live)
            return null;
        Vector2 at = mouse.position.ReadValue();
        pointer = cam.ScreenPointToRay(at);
        return surface.TryProject(cam, at, out Vector3 point) ? point : (Vector3?)null;
    }

    /// <summary>One dater's motion this frame, every part on its spring (MotionKnobs; cuts under Reduced Motion).</summary>
    private void Move(Handle handle, float dt, Vector3? hand, Ray pointer)
    {
        if (handle.Click == null)
            return;
        MotionKnobs knobs = UiMotion.Knobs;
        bool still = UiMotion.Amount.Still;
        Transform root = handle.Click.transform;
        float perMetre = PerMetre(root);
        bool carried = handle == _carried;

        if (handle.Stroke == Stroke.Rise)
        {
            float u = Mathf.Clamp01((UiMotion.Now - handle.RiseFrom) / Mathf.Max(1e-3f, knobs.stampRiseSeconds));
            float lifted = 1f - (1f - u) * (1f - u) * (1f - u); // out-cubic: quick off the hand, easing at the top
            root.localPosition = handle.PressedAt + Vector3.up * (knobs.stampLift * lifted * perMetre);
            if (u >= 1f)
                Slam(handle);
        }
        if (handle.Stroke == Stroke.Down || handle.Stroke == Stroke.Up)
        {
            SpringTuning tuning = knobs.Get(handle.Stroke == Stroke.Down ? knobs.daterFeel : knobs.daterReleaseFeel);
            // The way up settles loosely (a millimetre): the dater heads back to the rack while its last wobble dies out.
            bool moving = handle.Stroke == Stroke.Down ? handle.Depth.Step(dt, tuning, 1e-5f, 1e-3f) : handle.Depth.Step(dt, tuning, 1e-3f, 0.05f);
            float depth = handle.Depth.Value, drop = handle.Drop;
            // The stroke is in metres; the dater's parent (the drawer, DeskConfigSO.stampDrawerScale) may be scaled.
            root.localPosition = handle.PressedAt + Vector3.down * (Mathf.Min(depth, drop) * perMetre);
            if (handle.Body != null)
                handle.Body.localPosition = handle.BodyHome + Vector3.down * (Mathf.Max(0f, depth - drop) * perMetre);
            if (handle.Stroke == Stroke.Down)
            {
                if (!handle.Contact && depth >= drop + knobs.daterCompress * 0.8f)
                    Bottom(handle);
                if (handle.Contact && UiMotion.Now - handle.ContactAt >= knobs.daterQuickHold)
                    Release(handle);
            }
            else if (!moving)
            {
                EndStroke(handle);
                Return(handle);
            }
        }

        if (handle.Returning)
        {
            bool moving = handle.Back.Step(dt, knobs.Get(knobs.stampFeel), 1e-4f, 1e-3f);
            if (still)
            {
                handle.Back.Snap(1f);
                moving = false;
            }
            root.localPosition = Vector3.LerpUnclamped(handle.ReturnFrom, handle.Home, handle.Back.Value);
            root.position += Up * ReturnRise(handle, root.position);
            if (!moving)
            {
                root.localPosition = handle.Home;
                handle.Returning = false;
                Seated(handle);
            }
        }

        bool home = !carried && handle.Stroke == Stroke.None && !handle.Returning;
        if (home)
            Answer(handle, dt, hand, pointer, perMetre);

        // The body's squash on impact, about its foot.
        if (handle.Body != null && (!handle.Squash.AtRest || handle.Body.localScale != Vector3.one))
        {
            handle.Squash.Step(dt, knobs.Get(knobs.stampFeel), 1e-4f, 1e-2f);
            float s = Mathf.Clamp(handle.Squash.Value, -1f, 1f) * knobs.stampSquash;
            handle.Body.localScale = new Vector3(1f + s / 2f, 1f - s, 1f + s / 2f);
            if (handle.Stroke == Stroke.None)
                handle.Body.localPosition = handle.BodyHome;
            handle.Body.localPosition += Vector3.up * (handle.BodyFoot * s);
        }

        // The handle's follow-through as the stroke springs up.
        if (!handle.Wobble.AtRest)
        {
            handle.Wobble.Step(dt, knobs.Get(knobs.daterReleaseFeel), 0.01f, 0.5f);
            if (!home)
                root.localRotation = handle.HomeTurn * Quaternion.AngleAxis(handle.Wobble.Value, Vector3.right);
        }

        // A refusal's bounce off the paper rides on top of wherever the dater is (up and back down).
        if (!handle.Sway.AtRest || handle.SwayShown != 0f)
        {
            handle.Sway.Step(dt, knobs.Get(knobs.refuseFeel), 1e-5f, 1e-3f);
            float sway = handle.Sway.Value;
            bool placed = !carried; // every other state sets the dater's place outright this frame
            root.localPosition += Vector3.up * ((placed ? sway : sway - handle.SwayShown) * perMetre);
            handle.SwayShown = sway;
        }

        if (handle.Clicks.Count > 0 && UiMotion.Now >= handle.NextClick)
        {
            int wheel = handle.Clicks.Dequeue();
            int notches = wheel == 0 ? DaterWheels.DayNotches : wheel == 1 ? DaterWheels.MonthNotches : DaterWheels.YearNotches;
            if (wheel < handle.WheelAngle.Length)
                handle.WheelAngle[wheel].Target += 360f / notches;
            CueSounds.Play(SoundCues.DaterWheelClick, sound, Pitch());
            handle.NextClick = UiMotion.Now + knobs.daterWheelClick;
        }
        for (int w = 0; w < handle.WheelAngle.Length; w++)
            if (!handle.WheelAngle[w].AtRest)
            {
                if (still)
                    handle.WheelAngle[w].Snap(handle.WheelAngle[w].Target);
                else
                    handle.WheelAngle[w].Step(dt, knobs.Get(knobs.wheelFeel), 0.01f, 0.1f);
                ApplyWheel(handle, w);
            }
    }

    /// <summary>
    /// A dater at home answers the hand (the feel bible's B3): the pointer
    /// over it lifts it HoverLift in its cradle (Balanced), the hand within
    /// TipReach of it tips it toward the hand, up to TipDegrees as it nears,
    /// and a seating dip settles (Cradle). Only while it takes input; still
    /// under Reduced Motion.
    /// </summary>
    private void Answer(Handle handle, float dt, Vector3? hand, Ray pointer, float perMetre)
    {
        MotionKnobs knobs = UiMotion.Knobs;
        Transform root = handle.Click.transform;
        bool usable = Usable(handle) && !UiMotion.Amount.Still;
        bool over = usable && hand.HasValue && handle.Box != null && handle.Box.enabled && handle.Box.Raycast(pointer, out _, AimLength);
        handle.Lift.Target = over ? 1f : 0f;
        float near = float.MaxValue;
        if (usable && hand.HasValue)
        {
            Vector3 flat = Vector3.ProjectOnPlane(hand.Value - root.position, Up);
            near = flat.magnitude;
            if (root.parent != null && near > 1e-4f)
            {
                Vector3 local = root.parent.InverseTransformDirection(flat);
                local.y = 0f;
                if (local.sqrMagnitude > 1e-10f)
                    handle.Toward = local.normalized;
            }
        }
        handle.Tip.Target = near < TipReach ? TipDegrees * (1f - near / TipReach) : 0f;
        if (!handle.Lift.AtRest)
            handle.Lift.Step(dt, knobs.Get(MotionFeel.Balanced), 1e-4f, 1e-3f);
        if (!handle.Tip.AtRest)
            handle.Tip.Step(dt, knobs.Get(MotionFeel.Balanced), 0.01f, 0.1f);
        if (!handle.Seat.AtRest)
            handle.Seat.Step(dt, knobs.Get(knobs.cradleFeel), 1e-5f, 1e-3f);
        root.localPosition = handle.Home + Vector3.up * ((handle.Lift.Value * HoverLift + handle.Seat.Value) * perMetre);
        Quaternion tip = Quaternion.FromToRotation(Vector3.up, (Vector3.up + handle.Toward * Mathf.Tan(handle.Tip.Value * Mathf.Deg2Rad)).normalized);
        root.localRotation = tip * handle.HomeTurn * Quaternion.AngleAxis(handle.Wobble.Value, Vector3.right);
    }

    /// <summary>A dater back in its cradle: it seats with a dip (the cradle's lock bounce) and the seat's click (the date wheels' ratchet click, pitched down for the heavier catch, until the rack's own sound comes).</summary>
    private void Seated(Handle handle)
    {
        MotionAmount amount = UiMotion.Amount;
        if (!amount.Still)
            handle.Seat.Kick(-UiMotion.Knobs.Get(UiMotion.Knobs.cradleFeel).KickFor(SeatDip * amount.Share));
        CueSounds.Play(SoundCues.DaterWheelClick, sound, LockPitch);
    }

    /// <summary>How many of <paramref name="root"/>'s local units make a metre along the desk's up (its parent, the drawer, is scaled by DeskConfigSO.stampDrawerScale).</summary>
    private static float PerMetre(Transform root) => root.parent != null && root.parent.lossyScale.y > 1e-4f ? 1f / root.parent.lossyScale.y : 1f;

    /// <summary>Ends a stroke where it started: a print still owed lands now (StampInk), the body home, the depth at rest.</summary>
    private void EndStroke(Handle handle)
    {
        if (handle.Stroke == Stroke.None)
            return;
        PrintOwed(handle);
        handle.Stroke = Stroke.None;
        handle.Depth.Snap(0f);
        if (handle.Body != null)
            handle.Body.localPosition = handle.BodyHome;
        handle.Click.transform.localPosition = handle.PressedAt;
        Show();
    }

    /// <summary>Sends a dater away from the rack back to its place on a firm spring (nothing when it is there, carried or stroking).</summary>
    private void Return(Handle handle)
    {
        if (handle.Click == null || handle == _carried || handle.Stroke != Stroke.None)
            return;
        Vector3 at = handle.Click.transform.localPosition;
        if ((at - handle.Home).sqrMagnitude < 1e-10f)
            return;
        handle.ReturnFrom = at;
        handle.Back = Spring.At(0f);
        handle.Back.Target = 1f;
        handle.Returning = true;
    }

    /// <summary>The drawer's slide: 0 closed (under the desk's near edge, out of frame), 1 out.</summary>
    private Spring _slide = Spring.At(0f);

    /// <summary>Where the rack was laid (its place when out), the way toward the chair, and whether it was laid.</summary>
    private Vector3 _laidAt, _laidNear;
    private bool _laid, _wasOpen, _out, _hidden;

    /// <summary>How far toward the chair the closed drawer rests (metres): DeskConfigSO.stampDrawerReach at least, more where a view sees further (OutOfFrameReach).</summary>
    private float _reach;

    /// <summary>The rack's renderers (gathered when the drawer opens or closes; the painted look is worn after Lay).</summary>
    private Renderer[] _rackRenderers = System.Array.Empty<Renderer>();

    /// <summary>
    /// The stamp drawer (Saleh: "the stamp drawer is always visible??", "a heavy
    /// brass drawer ... as the drawer opens when you summon the stamps"): it
    /// rests closed toward the chair, past the near edge of every view's frame, until the desk view
    /// is on with a case open (<paramref name="open"/>; <paramref name="away"/>:
    /// a dater is out, so it stays out). It slides up on a heavy spring and one
    /// drawer_open cue plays as it starts; the daters take input once it is out.
    /// </summary>
    private void MoveDrawer(float dt, bool open, bool away)
    {
        if (!_laid || config == null)
            return;
        bool want = open || away;
        if (want != _wasOpen || _rackRenderers.Length == 0)
        {
            bool opening = want && !_wasOpen, closing = !want && _wasOpen;
            _wasOpen = want;
            _rackRenderers = rack.GetComponentsInChildren<Renderer>(true);
            if (opening)
            {
                _reach = Mathf.Max(_reach, OutOfFrameReach());
                Sounds.Play(SoundCues.DrawerOpen);
            }
            else if (closing)
                Sounds.Play(SoundCues.DrawerClose); // the shut drawer was silent (stamp_drawer sound red)
        }
        _slide.Target = want ? 1f : 0f;
        if (UiMotion.Amount.Still)
            _slide.Snap(_slide.Target);
        else
            _slide.Step(dt, config.stampDrawerSlide);
        float out01 = Mathf.Clamp01(_slide.Value);
        rack.position = _laidAt + _laidNear * (Mathf.Max(_reach, config.stampDrawerReach) * (1f - out01));
        bool hide = !want && out01 < 0.002f;
        if (hide != _hidden)
        {
            _hidden = hide;
            foreach (Renderer r in _rackRenderers)
                if (r != null)
                    r.enabled = !hide;
        }
        bool isOut = want && out01 >= 0.97f;
        if (isOut != _out)
        {
            _out = isOut;
            Show();
        }
    }

    /// <summary>
    /// The least rest distance toward the chair (from DeskConfigSO.stampDrawerReach up, in 0.1 m steps)
    /// at which the whole rack is outside the main camera's frame, measured as the drawer starts to
    /// open (the camera is still in the view it closes back to). Run 5 measured it: 1.6 m hides it at
    /// 16:9 but the 5:4 office view sees the rack there.
    /// </summary>
    private float OutOfFrameReach()
    {
        Camera cam = Camera.main;
        if (cam == null || !BoxBounds(out Bounds box))
            return config.stampDrawerReach;
        Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
        for (float d = config.stampDrawerReach; d < 8f; d += 0.1f)
        {
            Vector3 shift = _laidAt + _laidNear * d - rack.position;
            var seen = new Bounds(rack.TransformPoint(box.center) + shift, Vector3.zero);
            for (int i = 0; i < 8; i++)
                seen.Encapsulate(rack.TransformPoint(new Vector3((i & 1) == 0 ? box.min.x : box.max.x, (i & 2) == 0 ? box.min.y : box.max.y, (i & 4) == 0 ? box.min.z : box.max.z)) + shift);
            if (!GeometryUtility.TestPlanesAABB(planes, seen))
                return d;
        }
        return 8f;
    }

    /// <summary>
    /// The cradles this frame (DrawerSequence on MotionKnobs' cradle tunings;
    /// a snap under Reduced Motion): up while a case is open (the passport
    /// known), DENIED then APPROVED, a click as each locks (a lock lets its
    /// dater take input) or lands; down when it ends, a cradle waiting while
    /// its dater is away from its place.
    /// </summary>
    private void MoveCradles(float dt)
    {
        bool away = false;
        foreach (Handle h in _handles)
            away |= h == _carried || h.Stroke != Stroke.None || h.Returning;
        bool open = _passport >= 0; // the cradles stand on the case's first frame (R6, BUG-73b), the drawer out or not
        MoveDrawer(dt, open && _flow.NeedsStamp && (deskView == null || deskView.IsOn), away); // the drawer shuts once the passport has its stamp (Saleh: "hide it when not needed")
        if (drawer == null || (_drawer.Closed && !open))
            return;
        DrawerEvents events = _drawer.Step(dt, open, UiMotion.Knobs, UiMotion.Amount.Still, away);
        drawer.Pose(_drawer.Raise(DrawerSequence.Denied), _drawer.Raise(DrawerSequence.Approved));
        if (events != DrawerEvents.None)
        {
            // Each cradle's lock (and landing) clicks: the date wheels' ratchet click, pitched down for the heavier catch.
            CueSounds.Play(SoundCues.DaterWheelClick, sound, LockPitch);
            Show();
        }
    }

    /// <summary>The pitch of a cradle's lock click (the wheels' ratchet click, lower: a heavier catch).</summary>
    private const float LockPitch = 0.62f;

    /// <summary>The pitch of the refusal's thunk standing in for the bare desk's thump until stamp_miss is delivered (lower: wood).</summary>
    private const float MissPitch = 0.8f;

    private void Play(AudioClip clip, float pitch)
    {
        if (sound == null || clip == null)
            return;
        Sounds.PlayClip("stamp_thunk", clip, pitch, sound.volume);
        QaSignals.Sound(clip); // the QA rig's press-to-sound check (GATE-13): this clip is the tray's own, outside the sound bank
    }

    /// <summary>A button clicked leaves no selection behind (a selected button would take SPACE, the inspect key, as a press).</summary>
    private static void Deselect()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    /// <summary>The change is shown and announced.</summary>
    private void Raise()
    {
        Show();
        Changed?.Invoke();
    }

    /// <summary>True while <paramref name="handle"/> takes input: the daters are live, its cradle is locked upright (the built rack's daters stand all the time) and it is not mid-stroke (a re-grab can never cut a stroke: BUG-40a).</summary>
    private bool Usable(Handle handle) => Standing(handle) && (_out || !_laid);

    /// <summary>True while <paramref name="handle"/> stands for the player: Usable, but the drawer may still be on its way out (Present kicks it then).</summary>
    private bool Standing(Handle handle) => _acts && !_deadHold && (drawer == null || _drawer.Locked(handle.Lane)) && handle.Stroke == Stroke.None;

    /// <summary>The daters' input (Usable) and the hint: a note while it lasts; else, a dater carried, to let it go on the passport, or (stamped) to hand the papers back on the counter.</summary>
    private void Show()
    {
        foreach (Handle handle in _handles)
        {
            bool usable = Usable(handle);
            if (handle.Click != null)
                handle.Click.Interactable = usable;
            if (handle.Drag != null && handle.Drag.enabled != usable)
                handle.Drag.enabled = usable;
            if (handle.Reink != null)
                handle.Reink.Interactable = usable;
        }
        if (hint == null)
            return;
        string key = _passport < 0 || DeskDocument.ReadLifted ? null // a paper lifted to read keeps the hint off its print
            : _noteKey ?? (!_live ? null : _flow.CanHandBack ? "stamp.hint.handBack" : _carried != null ? "stamp.hint.place" : null);
        GameObject plate = hint.transform.parent != null ? hint.transform.parent.gameObject : hint.gameObject;
        if (plate.activeSelf != (key != null))
            plate.SetActive(key != null);
        if (key != null)
            hint.text = UiText.Get(key);
    }
}
