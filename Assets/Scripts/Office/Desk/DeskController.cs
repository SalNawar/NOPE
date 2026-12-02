using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// One case's papers on the desk, Papers, Please's way (Saleh 2026-10-06:
/// "copy the controls of Papers, Please 1:1"): papers handed over slide from
/// the traveller's side onto the counter (DeskCounter: a row of spots), small,
/// one after another, each landing with a slap (the staged hand-over,
/// BUG-49b: DeskConfigSO.handOverSeconds, DeskEvents.DocumentLanded on the
/// landing frame for FEEDBACK's sound; one paper bound per frame at most, from
/// a pool of clones made between cases, BUG-65g); left-press and drag moves a
/// document (DeskDraggable), the only way to move it, in either view. A paper
/// has one world size per zone, whatever the view (DOC-HANDLE, BUG-1; Saleh
/// 2026-10-20, D1: "we are doing the camera tilt no need to enlarge the
/// documents when you click them"; PaperSizes): small on the counter, its
/// reading size on the desk; a held paper changes size only as its pointer
/// crosses the counter's edge, under the cursor (a desk paper keeps its desk
/// size over the counter until the passport carries its verdict: it could
/// not stay there). A drop never changes its size, and it rests exactly where
/// it was released (DropResolver, BUG-6: its footprint at its final size,
/// kept wholly inside what the reading view shows and clear of every
/// obstacle in DeskObstacles and of the area the scanner hides, in one joint
/// solve: the least move, never one push after another). A document dropped
/// on the desk brings the reading view by itself (DeskView.TiltIn, the one
/// camera move a drop makes: Saleh's D1); a click on a paper only brings it
/// to the top of the stack (R6: no move, no size, no tilt). Each drop is
/// decided through DeskPapers: it stays in the zone it was dropped in, it
/// scans on the scanner (the dock under its footprint's centre, not the
/// pointer), it waits by the busy scanner (drop and go), it is refused (a
/// machine that does not take it, or a paper from the desk dropped on the
/// counter before the passport carries its verdict, with the note "Stamp the
/// passport first"): a refusal shakes in place and rests just clear of what
/// refused it, never flying back; or (any paper dropped on the counter once
/// the passport carries its verdict) the papers are handed back
/// (DeskStampTray.HandBack: the case is decided). Every paper lies upright
/// toward the chair (DeskView.LevelForward); dropped on the scanner it eases
/// square onto its bed (DeskScanner.BedFacing), a passport on the chip
/// reader's pad lies upright to the player sized to fit the pad (DockFit), and
/// each keeps its docked size until it is clear of the machine again; the dock
/// state is the case's (MachineOccupancy: cleared when a case begins and
/// ends) and no queue takes a paper out of a machine (BUG-24). In inspect mode
/// (SetInspecting) a click on a value picks it for comparison (FieldPicked)
/// and nothing else does. A right-click, Esc or a view key mid-drag cancels the
/// drag (the hold registry, ControlRules: the paper slides back to where it
/// was picked up). Papers stack by height (each place in the stack lifts a
/// sheet one step, the top one a little more so the order reads at a glance,
/// BUG-40b; a reorder shows in the same frame and raises DeskEvents.
/// StackChanged with each paper's rank for DOC-LOOK's contact shadow; the
/// rulebook takes a place in the stack too). A held paper or the held folder
/// is drawn above every prop (HeldOnTop). A document takes input only while
/// BoothCoordinator allows the papers, DeskPapers lets it be dragged and it is
/// not sliding; papers not allowed take no raycasts at all (spec R38). The
/// day's scanner upgrades (ScannerDay, from the day-start snapshot: BeginDay)
/// change the scan (the PC redesign SC2-SC4): with the Auto-Feed a click on
/// its tray puts every paper not scanned yet in DeskPapers' queue (FeedStack)
/// and each, once landed and not dragged nor in a machine, slides onto the
/// scanner by itself, in hand-over order, one at a time (FeedScanner); with
/// the Analysis a scan by hand takes the analysis pass (the longer scan), once
/// per document (DeskPapers.Pass), and ScanFinished says which pass it was. The
/// placeholder scanner shows its tray and lamp for the owned upgrades (SC6). At
/// the decision every paper goes back to the traveller (DeskEvents.CaseEnded).
/// </summary>
public sealed partial class DeskController : MonoBehaviour
{
    /// <summary>The desk the papers lie on.</summary>
    [SerializeField] private DeskSurface surface;

    /// <summary>The desk scanner.</summary>
    [SerializeField] private DeskScanner scanner;

    /// <summary>The inactive paper cloned per handed-over document.</summary>
    [SerializeField] private DeskDocument paperTemplate;

    /// <summary>Where paper clones live.</summary>
    [SerializeField] private Transform paperRoot;

    /// <summary>Where papers slide in from and back to: the traveller's side of the desk.</summary>
    [SerializeField] private Transform handOverPoint;

    /// <summary>The day-1 note on the scanner tray (its text comes from the config).</summary>
    [SerializeField] private TMP_Text scanHint;

    /// <summary>The desk tuning (scan time, slide and hand-over times, the stack's heights, the zones' sizes, the photo's tint, the note).</summary>
    [SerializeField] private DeskConfigSO config;

    /// <summary>The counter (optional: without it every paper lies on the desk and none is handed back by a drop).</summary>
    [SerializeField] private DeskCounter counter;

    /// <summary>The reading view (optional): a document dropped on the desk tilts into it, and a resting paper lies wholly inside what it shows.</summary>
    [SerializeField] private DeskView deskView;

    /// <summary>The stamps (optional): the passport's verdict, and the hand-back when the stamped passport is dropped on the counter.</summary>
    [SerializeField] private DeskStampTray stamps;

    /// <summary>The rulebook (optional): it lies in the papers' stack, over or under each paper as they were last touched, a dragged one above them all (Saleh 2026-10-06: "documents on desk like the folder with the rules are clipping with the desk").</summary>
    [SerializeField] private DeskRulebook rulebook;

    /// <summary>The desk machines (optional; the desk machines spec §1): the chip reader a paper is dropped on, the UV torch, each paper's UV layer.</summary>
    [SerializeField] private DeskHardware hardware;

    /// <summary>The desk machines (null when none are wired).</summary>
    public DeskHardware Hardware => hardware;

    /// <summary>Which machine holds which paper this case (the scanner's bed, the chip reader): cleared when a case begins and ends (BUG-24).</summary>
    private readonly MachineOccupancy _docks = new MachineOccupancy();

    /// <summary>The rulebook's place in the stack (papers are 0 and up).</summary>
    private const int RulebookId = -1;

    /// <summary>True while the rulebook is dragged (it lifts above the stack).</summary>
    private bool _rulebookDragged;

    /// <summary>Whether the rulebook's lift was last set for a drag (ApplyStack: a change eases its lift).</summary>
    private bool _rulebookLiftDragged;

    /// <summary>The case's papers by index (null until handed over).</summary>
    private readonly List<DeskDocument> _papers = new List<DeskDocument>();

    private readonly PaperStack _stack = new PaperStack();
    private IReadOnlyList<CaseDocument> _documents = Array.Empty<CaseDocument>();
    private IReadOnlyList<DocumentForm> _forms = Array.Empty<DocumentForm>();
    private TravellerLook _look;
    private CharacterArt _art;
    private DeskPapers _state;
    private bool _live;
    private bool _inspecting;
    private int _day;
    private int _scansToday;
    private int _readsToday;
    private int _handedOver;

    /// <summary>The day's scanner upgrades (BeginDay).</summary>
    private ScannerDay _scanners;

    /// <summary>The pair the case's last analysis pass marked (FlagAnalysis), which the beacon's click shows; null before one.</summary>
    private AnalysisMark? _flagged;

    /// <summary>The Auto-Feed's readiness rule, made once (no delegate per frame).</summary>
    private Func<int, bool> _landed;

    /// <summary>The papers dropped on the busy scanner, waiting by the glass (drop and go): once scanned they go back to where they were picked up, not to where they waited.</summary>
    private readonly HashSet<int> _waiting = new HashSet<int>();

    /// <summary>The arrival papers still to be handed over (one per hand-over beat: HandOverNext), and when the next may come (Time.time).</summary>
    private readonly Queue<int> _arrivals = new Queue<int>();
    private float _nextHandOverAt;

    /// <summary>Clones of the paper template made ready between cases (one per frame), bound when a paper is handed over.</summary>
    private readonly List<DeskDocument> _spare = new List<DeskDocument>();

    /// <summary>Each paper's last rank in the stack (DeskEvents.StackChanged raises only on a change).</summary>
    private readonly Dictionary<int, int> _ranks = new Dictionary<int, int>();

    /// <summary>The paper being dragged, or -1.</summary>
    private int _dragged = -1;

    /// <summary>True while the dragged paper's pointer is over the counter (its strip lights).</summary>
    private bool _overCounter;

    /// <summary>The office camera's level line to the scanner and its right (SetScannerView): the way the scanner's shadow falls and the chip reader's upright face. It is not the frame a rest is judged in (RestRight, RestForward).</summary>
    private Vector3 _viewRight = Vector3.right, _viewForward = Vector3.forward;

    /// <summary>
    /// The frame every rest is judged in (InViewFrame, DropResolver): the
    /// desk's own while it is bound (DeskLayout.Frame: the office camera's
    /// level right and forward, the axes the reading view is posed on and the
    /// frame every home's footprint is given in), else the office view's
    /// (SetScannerView). FOLD-01 (Saleh's playtest of 2026-10-28, point 4):
    /// the rests were judged along the office camera's line to the scanner,
    /// 27 degrees off the desk's axes once the scanner stood on the right
    /// rail. In that turned frame the reading view's four corners left a band
    /// only 10 cm deep, narrower than the folder, so every rest's depth was
    /// put at the band's middle (up to 470 px from the release at 1080p), and
    /// each keep-out grew to the box round its turned shape.
    /// </summary>
    private Vector3 RestRight => DeskLayout.Bound ? DeskLayout.Frame.Right : _viewRight;

    /// <inheritdoc cref="RestRight"/>
    private Vector3 RestForward => DeskLayout.Bound ? DeskLayout.Frame.Forward : _viewForward;

    /// <summary>How deep behind the scanner its body hides a paper from the office camera, in metres (SetScannerView).</summary>
    private float _scannerShadow;

    /// <summary>The obstacles' ids this desk registers (DeskObstacles): the scanner, the chip reader, the UV torch's cradle (until TOOLS registers its own).</summary>
    private const string ScannerObstacle = "desk.scanner", ReaderObstacle = "desk.chipReader", TorchObstacle = "desk.uvTorchCradle";

    /// <summary>Reused buffers: the registry's footprints (world), the keep-outs in the rest's frame, a paper's four corners.</summary>
    private readonly List<DeskRect> _footprints = new List<DeskRect>();
    private readonly List<DeskRect> _keepOut = new List<DeskRect>();
    private readonly Vector3[] _corners = new Vector3[4];

    /// <summary>True when the desk and all its parts are wired; otherwise documents reach the PC when handed over (InvestigationUIController).</summary>
    public bool IsReachable =>
        surface != null && scanner != null && paperTemplate != null && paperRoot != null && handOverPoint != null && config != null;

    /// <summary>True while a document is being dragged (a right-click or Esc cancels the drag first: ControlRules).</summary>
    public bool IsDragging => _dragged >= 0 || _slipHeld;

    /// <summary>Raised when a scan finishes, with the paper's index and its pass (ScanPass: the analysis pass for a first scan by hand with the Analysis Scanner): its scanned copy reaches the PC (the Investigation app's Documents tab), which marks the papers after an analysis.</summary>
    public event Action<int, ScanPass> ScanFinished;

    /// <summary>Raised when a value of a document is picked in inspect mode: the paper's index, the field's row and where it lights up.</summary>
    public event Action<int, DocumentRow, ICompareHighlight> FieldPicked;

    /// <summary>Raised when a document is dropped on the desk to be read, with its index (the steps checklist's "read").</summary>
    public event Action<int> PaperExamined;

    private void Awake()
    {
        _landed = Landed;
        if (scanHint != null && config != null)
            scanHint.text = UiText.Get(config.scanHintKey);
        if (stamps != null)
            stamps.Changed += ShowCounter;
        if (rulebook != null && config != null)
        {
            rulebook.ShowDepth(config);
            rulebook.UseConfig(config);
        }
        if (rulebook != null)
            rulebook.Laid += FolderLaid;
        if (rulebook != null && rulebook.Drag != null)
        {
            rulebook.Drag.DragBegan += RulebookLifted;
            rulebook.Drag.Dragged += RulebookDragged;
            rulebook.Drag.DragEnded += RulebookDropped;
            rulebook.Drag.DragCancelled += RulebookLifted;
            rulebook.Drag.Bound = FolderBound;
        }
        ResetStack();
        if (config != null)
            ApplyStack();
        RefreshHint();
        if (scanner != null)
        {
            scanner.TrayClicked += TrayClicked;
            scanner.BeaconClicked += BeaconClicked;
        }
    }

    private void TrayClicked() => FeedStack();

    private void BeaconClicked() => ShowFlagged();

    private void OnDestroy()
    {
        if (scanner != null)
        {
            scanner.TrayClicked -= TrayClicked;
            scanner.BeaconClicked -= BeaconClicked;
        }
        if (stamps != null)
            stamps.Changed -= ShowCounter;
        if (rulebook != null)
            rulebook.Laid -= FolderLaid;
        if (rulebook != null && rulebook.Drag != null)
        {
            rulebook.Drag.DragBegan -= RulebookLifted;
            rulebook.Drag.Dragged -= RulebookDragged;
            rulebook.Drag.DragEnded -= RulebookDropped;
            rulebook.Drag.DragCancelled -= RulebookLifted;
        }
        DeskObstacles.Desk.Unregister(ScannerObstacle);
        DeskObstacles.Desk.Unregister(ReaderObstacle);
        DeskObstacles.Desk.Unregister(TorchObstacle);
    }

    /// <summary>A paper's rotation lying upright toward the chair: its top away from it, along the office view's level forward.</summary>
    private Quaternion Upright => Quaternion.LookRotation(deskView != null ? deskView.LevelForward : Vector3.forward, Vector3.up);

    /// <summary>The stack with no case paper: the rulebook alone.</summary>
    private void ResetStack()
    {
        _stack.Clear();
        if (_slip != null)
            _stack.Add(SlipId); // the slip stays on the desk through a case's end and the next case's start
        _stack.Add(RulebookId);
        _ranks.Clear();
    }

    /// <summary>The rulebook's drag begins (lifted above the stack, drawn above every prop) or is cut short (back on top of it). A folder carried to its rest stays drawn above every prop until it lands (DeskRulebook.RestAt).</summary>
    private void RulebookLifted(DeskDraggable drag)
    {
        _rulebookDragged = drag.IsDragging;
        if (_rulebookDragged)
        {
            MeasureMachines();
            _held.PickUp();
            _folderHold = Vector3.zero;
            _folderCaught = _folderXOn = _folderYOn = false;
            _folderPointer = rulebook.transform.position;
        }
        else if (!rulebook.Carrying)
            rulebook.ShowHeld(null, 1f);
        _stack.BringToFront(RulebookId);
        if (config != null)
            ApplyStack();
    }

    /// <summary>The dragged rulebook is drawn above every prop (HeldOnTop), as a held paper is.</summary>
    private void RulebookDragged(DeskDraggable drag, Vector3 point)
    {
        _folderPointer = point;
        if (config != null)
            rulebook.ShowHeld(drag.DragCamera, HeldRatio(drag.DragCamera, rulebook.transform.position.y));
    }

    /// <summary>
    /// The rulebook dropped: it lies on top of the stack, where it was
    /// released (DropResolver: wholly in view, clear of every obstacle);
    /// dropped on a machine (the scanner or the chip reader: neither takes it,
    /// MachineIntake) the machine says no, the folder shakes in place and
    /// lies just clear of it (Saleh's 1018a playtest: "if is the wrong
    /// document it shouldnt go through the machience"); dropped on the counter
    /// it shakes its "no" (DeskRulebook) and lies just off it (BUG-6b: never a
    /// teleport back to where it was picked up); dropped on its pocket (the
    /// painted desk) it goes back in (DeskRulebook.PutAway).
    /// </summary>
    private void RulebookDropped(DeskDraggable drag, Vector3 released)
    {
        _rulebookDragged = false;
        Camera eye = drag.DragCamera;
        float ratio = config != null ? HeldRatio(eye, rulebook.transform.position.y) : 1f;
        rulebook.ShowHeld(null, 1f);
        if (config != null && surface != null && TryFolderFootprint(out DeskRect folder))
        {
            Vector3 at = rulebook.transform.position;
            // its footprint's centre (the rest's frame back to world x, z) decides the machine, as a paper's does
            Vector3 centre = surface.transform.position + RestRight * folder.CentreX + RestForward * folder.CentreY;
            if (rulebook.IntoPocket(released, centre))
            {
                // Let go on its pocket (the painted desk's red book; Saleh's playtest of 2026-10-28, point 5): it goes back in, eased.
                rulebook.PutAway();
                RulebookLifted(drag);
                return;
            }
            IPaperDock dock = DockAt(new DeskRect(centre.x, centre.z, 0f, 0f), at.y);
            bool refused = dock != null && !MachineIntake.Accepts(dock.Machine, MachineFeed.Folder);
            // Clear of the desk's objects too (DESK-PLAN's registry: DETAIN, the bell, the AVAILABLE sign, the glasses, the stamp
            // rack, the pocket...; Saleh's playtest of 2026-10-28, point 2: "folder clipping detain button"), as DOC-HANDLE keeps
            // it clear of the machines: a folder let go half over the back step lay through what stands there.
            Vector3 rest = RestOf(folder, at, counter != null && counter.Contains(released), true, "folder");
            if (rulebook.Opened)
                rest += OntoMat(rest); // an open folder let go near an edge lies with its spread whole on the mat (D66 rule 2); a shut one was held on it in the drag (FolderBound), so nothing moves it after the release (D67)
            // Along the desk, drawn above every prop as it was held (DeskRulebook.RestAt; FOLD-01 round 2, F4): over a casing's
            // height it hopped toward the camera, a quarter bigger, and through a tray's rim it went under it.
            List<Vector3> way = (rest - at).sqrMagnitude > 1e-8f ? new List<Vector3> { rest } : null;
            float seconds = way != null ? DeskCarry.Seconds(Vector3.Distance(at, rest), config.dockSpeed, config.paperSlideSeconds) : 0f;
            if (refused)
            {
                dock.Refuse();
                rulebook.Refused(way, seconds, eye, ratio);
            }
            else
                rulebook.RestAt(way, seconds, eye, ratio);
        }
        RulebookLifted(drag);
    }

    /// <summary>
    /// The folder came out of its pocket onto the mat or starts to open
    /// (DeskRulebook.Laid; D66, the director's call of 2026-11-12): open, it
    /// slides by its overhang so its spread lies whole on the mat (rule 2,
    /// OntoMat); then every desk paper under it that is not held slides
    /// aside, the shorter way along the desk that clears it and stays on the
    /// mat (rule 1, FolderRoom.Aside), so the rule rows show. Each move eases
    /// on the papers' slide; at once under Reduced Motion.
    /// </summary>
    private void FolderLaid()
    {
        if (config == null || !DeskLayout.Bound || !rulebook.TryBoxCorners(_folderCorners, rulebook.Opened))
            return;
        DeskFrame frame = DeskLayout.Frame;
        DeskRect folder = FrameRect(frame, _folderCorners, 8), mat = DeskLayout.Mat.Rect;
        Vector3 at = rulebook.transform.position, onto = rulebook.Opened ? OntoMat(at) : Vector3.zero;
        if (onto.sqrMagnitude > 1e-8f)
        {
            rulebook.RestAt(new List<Vector3> { at + onto }, Seconds(onto.magnitude));
            folder = new DeskRect(folder.CentreX + Vector3.Dot(onto, frame.Right), folder.CentreY + Vector3.Dot(onto, frame.Forward), folder.Width, folder.Height);
        }
        var lying = new List<DeskDocument>();
        var rects = new List<(float x, float y, float w, float h)>();
        for (int i = 0; i < _papers.Count; i++)
        {
            DeskDocument paper = _papers[i];
            if (paper == null || !paper.isActiveAndEnabled || paper.Zone != DeskZone.Desk || paper.Index == _dragged || _docks.IsDocked(paper.Index))
                continue;
            paper.RestCorners(paper.transform.position, _restingCorners);
            DeskRect r = FrameRect(frame, _restingCorners, 4);
            lying.Add(paper);
            rects.Add((r.CentreX, r.CentreY, r.Width, r.Height));
        }
        // all at once, so the papers fan out beside the folder and none piles on another (FolderRoom.AsideAll)
        (float x, float y)[] aside = FolderRoom.AsideAll(rects.ToArray(), (folder.CentreX, folder.CentreY, folder.Width, folder.Height), (mat.CentreX, mat.CentreY, mat.Width - 2f * config.matStitchInset, mat.Height - 2f * config.matStitchInset));
        for (int i = 0; i < lying.Count; i++)
        {
            DeskDocument paper = lying[i];
            float move = aside[i].x - rects[i].x;
            if (Mathf.Abs(move) < 1e-5f)
                continue;
            Vector3 target = paper.transform.position + frame.Right * move;
            paper.Carry(new List<Vector3> { target }, paper.transform.rotation, Seconds(Mathf.Abs(move)), () => ApplyLive(paper), null, true);
            ApplyLive(paper);
        }

        float Seconds(float length) => UiMotion.Amount.Still ? 0f : Mathf.Max(config.makeRoomSeconds, DeskCarry.Seconds(length, config.dockSpeed, config.paperSlideSeconds));
    }

    /// <summary>The move (world, along the desk) that brings the open folder's spread, its root at <paramref name="root"/>, whole onto the mat (D66 rule 2: RectClamp.Shift each way; shut, its full box: a let-go never lies past the mat); zero while the desk is unbound.</summary>
    private Vector3 OntoMat(Vector3 root)
    {
        // shut, the box at its full size (it grows as it is dragged out of its pocket), so a let-go never lies past the mat either
        if (!DeskLayout.Bound || !(rulebook.Opened ? rulebook.TryBoxCorners(_matCorners, true) : rulebook.TryFullBoxCorners(_matCorners)))
            return Vector3.zero;
        DeskFrame frame = DeskLayout.Frame;
        DeskRect box = FrameRect(frame, _matCorners, 8), mat = DeskLayout.Mat.Rect;
        Vector2 by = frame.Local(root) - frame.Local(rulebook.transform.position);
        float x = box.CentreX + by.x, y = box.CentreY + by.y;
        float dx = RectClamp.Shift(x - box.Width / 2f, x + box.Width / 2f, mat.CentreX - mat.Width / 2f, mat.CentreX + mat.Width / 2f, false);
        float dy = RectClamp.Shift(y - box.Height / 2f, y + box.Height / 2f, mat.CentreY - mat.Height / 2f, mat.CentreY + mat.Height / 2f, false);
        return frame.Right * dx + frame.Forward * dy;
    }

    /// <summary>OntoMat's buffer (the folder's eight box corners; FolderLaid holds _folderCorners meanwhile).</summary>
    private readonly Vector3[] _matCorners = new Vector3[8];

    /// <summary>
    /// Where the held folder's root may go (its drag's Bound; FOLD-01 round
    /// 2, the verifier's F3): its footprint at its full size wholly inside
    /// the area it may rest in (RestArea: the reading view and the desk short
    /// of the back step), so it is kept there as it is dragged, as Papers,
    /// Please keeps a held paper on the desk, and a release never slides
    /// after. What it may not lie over (a machine, a prop) still moves it
    /// clear at the release (RestOf). Allocates nothing.
    /// </summary>
    private Vector3 FolderBound(Vector3 at)
    {
        if (config == null || surface == null || rulebook == null || !rulebook.TryFullBoxCorners(_folderCorners))
            return at;
        // The box was taken where the root is now; the footprint goes with the root to at.
        DeskRect box = RestRect(_folderCorners, 8);
        Vector3 shift = at - rulebook.transform.position;
        var footprint = new DeskRect(box.CentreX + Vector3.Dot(shift, RestRight), box.CentreY + Vector3.Dot(shift, RestForward), box.Width, box.Height);
        Vector3 held = Inward(footprint, at, Vector3.zero, true, null, false, box, true); // the folder is never handed back, so it stops at the counter's edge while held (D67)
        Vector3 onto = OntoMat(held);
        if (rulebook.Opened)
            return held + onto; // open, it is held with its spread on the mat, so a let-go never slides after (D66 rule 2)
        // Shut: its full box is brought onto the mat, along each axis from the frame the pointer is over the mat in that axis (the
        // pocket lies off the mat to the left, so a folder pulled out of it follows the pointer one to one, Papers, Please), and
        // eased in (folderEaseSpeed a second) until it has caught up, so it never snaps. The pointer then still lies on the folder: the
        // shift needed is never more than the pointer's distance inside the box's edge.
        DeskFrame frame = DeskLayout.Frame;
        Vector2 pointer = frame.Local(_folderPointer);
        DeskRect mat = DeskLayout.Mat.Rect;
        float dx = Vector3.Dot(onto, frame.Right), dy = Vector3.Dot(onto, frame.Forward);
        _folderXOn |= Mathf.Abs(dx) < 1e-4f || Mathf.Abs(pointer.x - mat.CentreX) <= mat.Width / 2f;
        _folderYOn |= Mathf.Abs(dy) < 1e-4f || Mathf.Abs(pointer.y - mat.CentreY) <= mat.Height / 2f;
        Vector3 goal = frame.Right * (_folderXOn ? dx : 0f) + frame.Forward * (_folderYOn ? dy : 0f);
        _folderHold = _folderCaught ? goal : Vector3.MoveTowards(_folderHold, goal, config.folderEaseSpeed * Time.deltaTime);
        _folderCaught = _folderXOn && _folderYOn && (goal - _folderHold).sqrMagnitude < 1e-10f; // caught up only with both axes on, so a late axis eases in too
        return held + _folderHold;
    }

    /// <summary>The shut folder's hold on the mat in this drag (FolderBound): the shift in force, whether it has caught up with the shift asked for, and per axis whether the pointer has been over the mat; reset at each pick-up.</summary>
    private Vector3 _folderHold;
    private bool _folderCaught, _folderXOn, _folderYOn;

    /// <summary>The pointer's last point on the desk while the folder is dragged (RulebookDragged).</summary>
    private Vector3 _folderPointer;

    /// <summary>
    /// Where a held paper's root may go (its drag's Bound; F3): its footprint
    /// at the size it rests at in its zone wholly inside the area it may rest
    /// in (RestArea), as FolderBound, but only once it has lain wholly there
    /// in this drag and zone (HeldBound, DropResolver.Held; FOLD-01 round 3):
    /// a paper pulled from the counter follows the pointer one to one onto the
    /// desk, never held back at the back step's lip while it leaves the
    /// counter (Papers, Please). A paper that lay wholly there where it was
    /// picked up (a desk paper) is held from the first frame: the drag's first
    /// follow catches up the drag threshold, and a passport picked up 2 cm
    /// short of the lip went past it then and was never held (the round 2
    /// verifier's b06 at 1280x1024, round 3's first build). It is judged where
    /// its root lies once its size ends its ease (DeskDraggable.Regrown at
    /// DeskDocument.SettledGrabScale; FOLD-01 round 4, G2: judged at the
    /// counter's edge where a smaller offset had put it, the bound held a
    /// growing paper at the lip for 1 to 3 frames, up to 59.9 mm).
    /// With its settled footprint's centre over a machine (DockAt, the dock a
    /// release there goes to) it is not held back, so a wide paper's centre
    /// reaches the scanner's bed at the reading view's edge (the bounce of
    /// 2026-11-07: the chip card at the 0.6 m reading size never scanned).
    /// Allocates nothing.
    /// </summary>
    private Vector3 PaperBound(DeskDocument paper, Vector3 at)
    {
        if (config == null || surface == null || paper == null || paper.Drag == null)
            return at;
        float y = surface.transform.position.y;
        Vector3 lies = paper.transform.position;
        paper.RestCorners(new Vector3(lies.x, y, lies.z), _boundCorners);
        DeskRect where = RestRect(_boundCorners, 4);
        paper.RestCorners(new Vector3(at.x, y, at.z), _boundCorners);
        Vector3 grow = paper.Drag.Regrown(at, paper.SettledGrabScale) - at;
        DeskRect footprint = RestRect(_boundCorners, 4);
        Vector3 settled = at + grow;
        MachineFeed feed = FeedOf(paper);
        // Only a machine that takes this paper gives way: a refused paper is held clear of it, so it does not slide off after the release (Saleh item 14).
        IPaperDock over = DockAt(PaperFootprint(paper, settled), settled.y);
        bool overMachine = over != null && MachineIntake.Accepts(over.Machine, feed);
        // A desk paper with no verdict yet is not taken at the counter (DropOutcome.NotStamped): it is held clear of the counter, so the release does not push it off (Saleh item 14).
        bool verdict = stamps != null && stamps.HasVerdict;
        bool offCounter = _state.ZoneOf(paper.Index) == DeskZone.Desk && !verdict;
        // Once the passport carries its verdict the counter takes any paper: it is not held back on its way there, so in the desk view
        // the passport follows the pointer up onto the counter strip instead of stopping at the mat's top and jumping 150 px once the
        // pointer crosses the counter's edge (the owner's video of 2026-12-02). A drop short of the counter still comes to rest by Rest.
        return Inward(footprint, at, grow, paper.Zone == DeskZone.Desk, where, overMachine || verdict, null, offCounter, feed);
    }

    /// <summary>PaperBound's buffer (a paper's four corners).</summary>
    private readonly Vector3[] _boundCorners = new Vector3[4];

    /// <summary>
    /// <paramref name="at"/> moved by the bound (HeldBound): the held thing's
    /// <paramref name="footprint"/> (the rest's frame, with its root at
    /// <paramref name="at"/>), its root moved on by <paramref name="grow"/>
    /// (world: how far it still goes while its size ends its ease), kept
    /// wholly inside the area it may rest in (RestArea). With
    /// <paramref name="lies"/> (a paper: its footprint where it lies before
    /// this frame's move) it is not moved until it has lain wholly inside in
    /// this drag and zone, counting where it lay at the pick-up. The area is
    /// taken at each pick-up and again only when the held thing's size or
    /// zone changes (at the counter's edge), so a drag frame allocates
    /// nothing. <paramref name="overMachine"/> (a paper over a machine that
    /// takes a drop there) gives no move (HeldBound.Step).
    /// </summary>
    private Vector3 Inward(DeskRect footprint, Vector3 at, Vector3 grow, bool onDesk, DeskRect? lies = null, bool overMachine = false, DeskRect? from = null, bool offCounter = false, MachineFeed? feed = null)
    {
        if (_restArea == null)
            _restArea = RestArea;
        FillKeepOuts(onDesk, offCounter, feed);
        (float x, float y) = _held.Step(footprint, Vector3.Dot(grow, RestRight), Vector3.Dot(grow, RestForward), onDesk, lies, _restArea, overMachine, _keepOut, lies ?? from);
        if (Mathf.Approximately(x, 0f) && Mathf.Approximately(y, 0f))
            return at;
        return at + RestRight * x + RestForward * y;
    }

    /// <summary>The held paper's or folder's bound (Inward), picked up afresh at each drag's start.</summary>
    private readonly HeldBound _held = new HeldBound();

    /// <summary>RestArea as the bound asks for it (made once, so a drag frame allocates nothing).</summary>
    private Func<DeskRect, bool, DeskRect> _restArea;

    /// <summary>The rectangle enclosing the first <paramref name="count"/> of <paramref name="corners"/> in the rest's frame (InViewFrame's measure; allocates nothing).</summary>
    private DeskRect RestRect(Vector3[] corners, int count)
    {
        Vector3 origin = surface.transform.position, right = RestRight, forward = RestForward;
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < count; i++)
        {
            float x = Vector3.Dot(corners[i] - origin, right), y = Vector3.Dot(corners[i] - origin, forward);
            minX = Mathf.Min(minX, x);
            maxX = Mathf.Max(maxX, x);
            minY = Mathf.Min(minY, y);
            maxY = Mathf.Max(maxY, y);
        }
        return new DeskRect((minX + maxX) / 2f, (minY + maxY) / 2f, maxX - minX, maxY - minY);
    }

    /// <summary>The folder's eight box corners (TryFolderFootprint's buffer: no allocation per drop).</summary>
    private readonly Vector3[] _folderCorners = new Vector3[8];

    /// <summary>
    /// The footprints (the desk's frame, DeskLayout.Frame) of the things that
    /// rest on the desk now, into <paramref name="into"/> (cleared first):
    /// each case paper on the desk that is not held and in no machine, and
    /// the rulebook folder out of its pocket and not held. The desk's sliders
    /// stop short of them (DeskSlideIn, SlideRoom; FOLD-01: a thing let go
    /// lies where it is let go). Nothing while the desk is unbound. Allocates
    /// nothing (DeskSlideIn asks every frame).
    /// </summary>
    public void Resting(List<DeskRect> into)
    {
        into.Clear();
        if (!DeskLayout.Bound)
            return;
        DeskFrame frame = DeskLayout.Frame;
        for (int i = 0; i < _papers.Count; i++)
        {
            DeskDocument paper = _papers[i];
            if (paper == null || !paper.isActiveAndEnabled || paper.Zone != DeskZone.Desk || paper.Index == _dragged || _docks.IsDocked(paper.Index))
                continue;
            paper.RestCorners(paper.transform.position, _restingCorners);
            into.Add(FrameRect(frame, _restingCorners, 4));
        }
        if (rulebook != null && rulebook.isActiveAndEnabled && !_rulebookDragged && !rulebook.Pocketed && rulebook.TryBoxCorners(_restingFolder))
            into.Add(FrameRect(frame, _restingFolder, 8));
        SlipResting(into);
    }

    /// <summary>Resting's buffers (a paper's four corners, the folder's eight).</summary>
    private readonly Vector3[] _restingCorners = new Vector3[4], _restingFolder = new Vector3[8];

    /// <summary>The rectangle enclosing the first <paramref name="count"/> of <paramref name="corners"/> in <paramref name="frame"/> (allocates nothing).</summary>
    private static DeskRect FrameRect(DeskFrame frame, Vector3[] corners, int count)
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i < count; i++)
        {
            Vector2 c = frame.Local(corners[i]);
            x0 = Mathf.Min(x0, c.x);
            x1 = Mathf.Max(x1, c.x);
            y0 = Mathf.Min(y0, c.y);
            y1 = Mathf.Max(y1, c.y);
        }
        return new DeskRect((x0 + x1) / 2f, (y0 + y1) / 2f, x1 - x0, y1 - y0);
    }

    /// <summary>
    /// The folder's footprint on the desk (the rest's frame): its own box
    /// (DeskRulebook.TryBoxCorners: the board's side alone while shut, as the
    /// player sees it), else everything drawn under it. Saleh's playtest of
    /// 2026-10-28, point 4, "You move the folder and it snaps somewhere else":
    /// the renderers' bounds held the shut folder's cut left board, so the
    /// rest kept a whole unseen board in view and clear of the keep-outs, and
    /// a drop near the left of the view or of the machines' strips jumped by
    /// up to a board's width (QA-39).
    /// </summary>
    private bool TryFolderFootprint(out DeskRect folder)
    {
        if (rulebook.TryBoxCorners(_folderCorners))
        {
            folder = InViewFrame(_folderCorners);
            return folder.Width > 0f && folder.Height > 0f;
        }
        return TryFootprint(rulebook.transform, out folder);
    }

    /// <summary>The counter papers' centres on the screen (FitGrabPads; reused).</summary>
    private readonly List<(float x, float y)> _padCentres = new List<(float x, float y)>();

    /// <summary>The same list without the paper being fitted.</summary>
    private readonly List<(float x, float y)> _padOthers = new List<(float x, float y)>();

    /// <summary>Each frame: every paper on the counter takes a press in a box of at least DeskConfigSO.counterGrabPx on the screen (GrabPad: the nearest paper's centre wins where boxes meet).</summary>
    private void FitGrabPads()
    {
        if (config == null)
            return;
        Camera eye = Camera.main;
        _padCentres.Clear();
        for (int i = 0; i < _papers.Count; i++)
        {
            DeskDocument paper = _papers[i];
            (float x, float y) centre = default;
            bool on = paper != null && paper.isActiveAndEnabled && paper.WantsGrabPad && paper.TryScreenCentre(eye, out centre);
            _padCentres.Add(on ? centre : (float.NaN, float.NaN));
        }
        for (int i = 0; i < _papers.Count; i++)
        {
            DeskDocument paper = _papers[i];
            if (paper == null)
                continue;
            _padOthers.Clear();
            for (int j = 0; j < _padCentres.Count; j++)
                if (j != i && !float.IsNaN(_padCentres[j].x))
                    _padOthers.Add(_padCentres[j]);
            paper.FitGrabPad(eye, config.counterGrabPx, config.counterGrabMarginPx, _padOthers);
        }
    }

    /// <summary>True when document <paramref name="document"/> lies on the counter (the guide's arrow sits closer to a paper there: it shows tiny).</summary>
    public bool OnCounter(int document) => document >= 0 && document < _papers.Count && _papers[document] != null && _papers[document].Zone == DeskZone.Counter;

    /// <summary>The paper of document <paramref name="document"/>, or null when it is not on the desk.</summary>
    public DeskDocument PaperOf(int document) => document >= 0 && document < _papers.Count ? _papers[document] : null;

    /// <summary>Makes a spare paper ready (between hand-overs), hands the next arrival over on its beat, then advances a running scan (a finished paper slides back to where it was picked up, keeping its docked size until clear of the scanner) or feeds the idle scanner its next queued paper (the Auto-Feed Scanner).</summary>
    private void Update()
    {
        FitGrabPads();
        if (!HandOverNext())
            PrepareSpare();
        if (_state == null)
            return;
        if (!_state.ScannerBusy)
        {
            scanner.Sweep(-1f);
            FeedScanner();
            return;
        }

        // the scan waits, the lid open, until its paper lies on the bed
        int onBed = _state.Scanning;
        if (onBed >= 0 && onBed < _papers.Count && _papers[onBed] != null && _papers[onBed].IsSliding)
        {
            scanner.Sweep(-1f);
            return;
        }
        ScanPass pass = _state.Pass;
        int done = _state.Tick(Time.deltaTime);
        scanner.Sweep(_state.ScannerBusy ? _state.Progress : -1f, onBed >= 0 && onBed < _papers.Count && _papers[onBed] != null ? _papers[onBed].FaceTop : float.NaN, deskView == null || deskView.IsOn);
        if (done < 0)
            return;

        DeskDocument paper = _papers[done];
        // one dropped on the busy scanner waited on the desk: it comes back to where it was last picked up (its PickUpPosition), in the zone it lay in there (DeskPapers.Tick and Lift); docked meanwhile, its size changes only once it is clear
        if (paper.Zone != _state.ZoneOf(done))
            paper.SetZone(_state.ZoneOf(done), false);
        CarryOut(paper, EjectRest(paper, paper.Drag.PickUpPosition));
        scanner.Pulse();
        _scansToday++;
        RefreshHint();
        ScanFinished?.Invoke(done, pass);
    }

    /// <summary>
    /// The feed: while the scanner is idle, the next queued paper that lies
    /// still on the desk, in no machine, slides onto the bed and scans
    /// (DeskPapers.FeedNext: queue order, one at a time): a paper the Auto-Feed
    /// Scanner (SC3) took in goes back to where it lay, one dropped on the busy
    /// scanner (drop and go, the scanner app spec §1) back to where it was
    /// picked up.
    /// </summary>
    private void FeedScanner()
    {
        int next = _state.FeedNext(_landed);
        if (next < 0)
            return;

        // An Auto-Fed paper goes back to where it lay once scanned, as a dragged paper goes back to where it was picked up.
        if (!_waiting.Remove(next))
        {
            _papers[next].Drag.RememberPosition();
            if (_scanners.AutoFeed && scanner != null)
                scanner.Fed(); // the Auto-Feed tray's rollers take it in
        }
        _stack.BringToFront(next);
        StartScan(_papers[next]);
    }

    /// <summary>True when paper <paramref name="i"/> lies still on the desk: handed over, landed, not being dragged and in no machine (a queue never takes a paper from the chip reader: BUG-24).</summary>
    private bool Landed(int i) => _papers[i] != null && !_papers[i].IsSliding && _dragged != i && _docks.FreeToFeed(i);

    /// <summary>
    /// The office view the scanner hides papers from (the office binder, from
    /// the art office's camera): its level forward on the desk and the depth
    /// behind the scanner its body hides (ScannerClearance.Shadow). From then
    /// on no paper rests in the scanner's blocked area (the desk-first
    /// redesign, item 4), and the chip reader lays a passport upright to the
    /// player.
    /// </summary>
    public void SetScannerView(Vector3 levelForward, float shadow)
    {
        levelForward = Vector3.ProjectOnPlane(levelForward, Vector3.up);
        if (levelForward.sqrMagnitude < 1e-6f)
            return;
        _viewForward = levelForward.normalized;
        _viewRight = Vector3.Cross(Vector3.up, _viewForward);
        _scannerShadow = Mathf.Max(0f, shadow);
        if (hardware != null && hardware.Reader != null)
            hardware.Reader.FaceThePlayer(_viewForward);
    }

    /// <summary>An analysis pass ended (CaseDocumentsPresenter) with the pair it marked (null: none): the Analysis beacon on the scanner pops, and its click shows that pair (ShowFlagged; a pass that marks nothing keeps the case's last pair).</summary>
    public void FlagAnalysis(AnalysisMark? mark)
    {
        if (mark.HasValue)
            _flagged = mark;
        if (scanner != null)
            scanner.Flag(mark.HasValue);
    }

    /// <summary>
    /// The Auto-Feed tray clicked (Saleh 2026-10-18, demo 1018a note 14: "feed a
    /// stack in one go"; the desk machines spec §10): every paper handed over
    /// and not scanned yet this case feeds through the scanner by itself, one
    /// after another in hand-over order (DeskPapers.FeedStack), each back
    /// where it lay; the tray whirrs either way. Returns how many papers it
    /// took (0: nothing left to scan). Nothing without the Auto-Feed Scanner
    /// installed today.
    /// </summary>
    public int FeedStack()
    {
        if (_state == null || !_scanners.AutoFeed)
            return 0;
        int fed = _state.FeedStack().Count;
        if (scanner != null)
            scanner.Stacked(fed);
        return fed;
    }

    /// <summary>
    /// The Analysis beacon clicked (the desk machines spec §10: "click it to
    /// jump to the flagged pair"): the two papers of the pair the case's last
    /// analysis marked come to the top of the stack, each marked box tinted
    /// (DeskConfigSO.analysisFlagTint, for the case, under a logged
    /// difference's mark, which it never covers), and the beacon pops lit
    /// again. Nothing is picked or logged: the clerk still compares the two.
    /// False (the beacon pops unlit) before any pair is marked or with neither
    /// paper on the desk.
    /// </summary>
    public bool ShowFlagged()
    {
        bool shown = false;
        if (_state != null && _flagged.HasValue)
        {
            AnalysisMark m = _flagged.Value;
            foreach ((int doc, int field) in new[] { (m.DocA, m.FieldA), (m.DocB, m.FieldB) })
            {
                DeskDocument paper = doc >= 0 && doc < _papers.Count ? _papers[doc] : null;
                if (paper == null || !_state.CanDrag(doc))
                    continue;
                int slot = paper.SlotOfRow(field);
                if (slot >= 0 && !paper.Marked(slot) && config != null)
                    paper.SetMarked(slot, config.analysisFlagTint);
                _stack.BringToFront(doc);
                shown = true;
            }
            if (shown)
                ApplyStack();
        }
        if (scanner != null)
            scanner.Flag(shown);
        return shown;
    }

    /// <summary>Starts a day with its scanner upgrades (<paramref name="scanners"/>: the day-start snapshot's, so a scanner bought tonight works tomorrow): nothing read or scanned yet (the scan note may show again on its days); the placeholder scanner shows the owned upgrades' parts.</summary>
    public void BeginDay(int day, ScannerDay scanners)
    {
        _day = day;
        _scanners = scanners;
        _scansToday = 0;
        _readsToday = 0;
        if (scanner != null)
            scanner.ShowUpgrades(scanners);
        RefreshHint();
    }

    /// <summary>Starts a case's papers, each printing its form (<paramref name="forms"/>, by paper; a photo document shows <paramref name="look"/>); the documents handed over on arrival slide onto the counter one after another (HandOverNext); the first of them is the passport (the stamps' verdict is its). No paper is in any machine.</summary>
    public void BeginCase(IReadOnlyList<CaseDocument> docs, IReadOnlyList<DocumentForm> forms, TravellerLook look, CharacterArt art)
    {
        Sounds.Play(SoundCues.CallNext);
        _caseNo++;
        _documents = docs ?? Array.Empty<CaseDocument>();
        _forms = forms ?? Array.Empty<DocumentForm>();
        _look = look;
        _art = art;
        _state = new DeskPapers(_documents, config.scanSeconds, config.analysisScanSeconds, _scanners);
        _flagged = null;
        _papers.Clear();
        for (int i = 0; i < _state.Count; i++)
            _papers.Add(null);
        ResetStack();
        _docks.Clear();
        _handedOver = 0;
        _handTarget.Clear();
        _dragged = -1;

        int passport = _state.ArrivalIndices.Count > 0 ? _state.ArrivalIndices[0] : -1;
        _arrivals.Clear();
        foreach (int i in _state.ArrivalIndices)
            _arrivals.Enqueue(i);
        _nextHandOverAt = Time.time;
        if (stamps != null)
            stamps.BeginCase(passport);
        ShowCounter();
        RefreshHint();
        CaseBegun?.Invoke();
    }

    /// <summary>Raised when a case's papers begin (the booth re-applies: the note reads the new case's papers).</summary>
    public event Action CaseBegun;

    /// <summary>True when the case's papers come without a click (it has arrival papers: on the counter or on their way).</summary>
    public bool HasArrivalPapers => _state != null && _state.ArrivalIndices.Count > 0;

    /// <summary>Hands paper <paramref name="i"/> over now (a paper the desk asked for); nothing unless DeskPapers agrees (a paper is handed over once).</summary>
    public void HandOver(int i) => HandOverNow(i);

    /// <summary>The next arrival paper is handed over on its beat (one per frame at most, DeskConfigSO.handOverStagger apart); true when one was.</summary>
    private bool HandOverNext()
    {
        if (_arrivals.Count == 0 || Time.time < _nextHandOverAt)
            return false;
        HandOverNow(_arrivals.Dequeue());
        _nextHandOverAt = Time.time + (config != null ? config.handOverStagger : 0f);
        return true;
    }

    /// <summary>Makes one clone of the paper template ready while fewer than DeskConfigSO.paperPool wait (one per frame, never on a hand-over's frame): call-next binds a ready paper instead of building one (BUG-65g).</summary>
    private void PrepareSpare()
    {
        if (config == null || paperTemplate == null || paperRoot == null || _spare.Count >= config.paperPool)
            return;
        DeskDocument spare = Instantiate(paperTemplate, paperRoot);
        spare.gameObject.SetActive(false);
        _spare.Add(spare);
    }

    /// <summary>A clone of the paper template: a ready one, else a new one.</summary>
    private DeskDocument TakeSpare()
    {
        if (_spare.Count == 0)
            return Instantiate(paperTemplate, paperRoot);
        DeskDocument paper = _spare[_spare.Count - 1];
        _spare.RemoveAt(_spare.Count - 1);
        return paper;
    }

    /// <summary>
    /// Hands paper <paramref name="i"/> over: a ready clone of the template
    /// appears at the hand-over point, small, on top of the stack, and slides
    /// to the next spot on the counter (reused in turn) in
    /// DeskConfigSO.handOverSeconds, landing with a slap (DeskDocument.Land,
    /// DeskEvents.DocumentLanded on that frame). Nothing happens unless
    /// DeskPapers agrees (a paper is handed over once).
    /// </summary>
    private void HandOverNow(int i)
    {
        if (_state == null || !_state.HandOver(i))
            return;

        DeskDocument paper = TakeSpare();
        paper.transform.SetPositionAndRotation(handOverPoint.position, Upright * Quaternion.Euler(0f, (i % 2 == 0 ? 1f : -1f) * config.handOverTwist, 0f));
        paper.gameObject.SetActive(true);
        paper.Bind(i, _documents[i], i < _forms.Count ? _forms[i] : null, config);
        DocumentForm form = i < _forms.Count ? _forms[i] : null;
        bool photo = _documents[i] != null && (_documents[i].showsPhoto || (form != null && ArtLayout.ShowsPhoto(form.Spec, form.Data)));
        paper.ShowPhoto(photo ? _look : null, _art, config.travellerTint);
        paper.SetZone(DeskZone.Counter, true);
        paper.SetInspecting(_inspecting);

        DeskDraggable drag = paper.Drag;
        drag.Init(surface);
        drag.DragBegan += HandleDragBegan;
        drag.Dragged += HandleDragged;
        drag.DragEnded += HandleDragEnded;
        drag.DragCancelled += HandleDragCancelled;
        drag.Bound = at => PaperBound(paper, at); // held inside where it may rest (FOLD-01 round 2, F3)
        paper.Clicked += HandlePaperClicked;

        _papers[i] = paper;
        _stack.Add(i);
        ApplyStack();
        if (hardware != null)
            hardware.PaperAdded(paper, _documents[i] != null ? _documents[i].formNumber : null);

        int spot = counter != null ? FirstClearSpot(paper) : _handedOver;
        Vector3 target = counter != null ? counter.Spot(spot) : surface.transform.position;
        _handedOver = spot + 1;
        _handTarget[i] = target;
        target = Rest(paper, target, false);
        Vector3 from = paper.CarriedFrom;
        paper.Carry(Way(from, target, Grow(paper)), Upright, config.handOverSeconds, () =>
        {
            ApplyLive(paper);
            paper.Land();
            DeskEvents.RaiseDocumentLanded(paper);
        });
        ApplyLive(paper);
        RefreshHint();
    }

    /// <summary>Where each handed-over paper lands on the counter (by index): a paper still sliding counts there, not where it is (FirstClearSpot).</summary>
    private readonly Dictionary<int, Vector3> _handTarget = new Dictionary<int, Vector3>();

    /// <summary>
    /// The counter spot paper <paramref name="paper"/> lands on: the next one, or the first after it where it lies clear of
    /// the papers on the counter (documents-15: Saleh 2026-10-07, "documents overlap"; two wide sheets at the spots 0.17 m apart
    /// lay over each other). A paper the player moved to the desk is not counted (D67); with no clear spot it takes the next one.
    /// </summary>
    private int FirstClearSpot(DeskDocument paper)
    {
        (float x, float y) Local(Vector3 world) => DeskLocal(world);
        return DeskZones.FirstClear(k => Local(counter.Spot(k)), _handedOver, 2 * config.counterSpots, TakenRects(paper, true), paper.ZoneSize.x, paper.ZoneSize.y, CounterGap);
    }

    /// <summary>A world point in the desk's rest frame (right, forward) from the surface's origin.</summary>
    private (float x, float y) DeskLocal(Vector3 world)
    {
        Vector3 d = world - surface.transform.position;
        return (Vector3.Dot(d, RestRight), Vector3.Dot(d, RestForward));
    }

    /// <summary>The rectangles of the papers lying on the desk (centre x, centre y, width, height in the desk's rest frame), <paramref name="paper"/> and docked papers left out; a paper still sliding counts where it lands. <paramref name="counterOnly"/>: only those on the counter.</summary>
    private List<(float x, float y, float w, float h)> TakenRects(DeskDocument paper, bool counterOnly)
    {
        var taken = new List<(float x, float y, float w, float h)>();
        for (int j = 0; j < _papers.Count; j++)
        {
            DeskDocument other = _papers[j];
            if (other == null || other == paper || other.IsDocked || (counterOnly && other.Zone != DeskZone.Counter))
                continue;
            (float x, float y) = DeskLocal(other.IsSliding && _handTarget.TryGetValue(j, out Vector3 landing) ? landing : other.transform.position);
            taken.Add((x, y, other.ZoneSize.x, other.ZoneSize.y));
        }
        return taken;
    }

    /// <summary>How many places beside its pick-up place a machine tries for an ejected paper.</summary>
    private const int EjectTries = 8;

    /// <summary>
    /// Where a paper a machine ejects rests: its pick-up place <paramref name="pickUp"/> (Rest) when no other paper lies there,
    /// else the first place beside it, right then left, that lies clear the same way the counter's spots do (DeskZones.FirstClear;
    /// documents-15: a paper the player put there during the scan is never moved, D67); with no clear place, the pick-up place.
    /// </summary>
    private Vector3 EjectRest(DeskDocument paper, Vector3 pickUp)
    {
        if (surface == null)
            return Rest(paper, pickUp, false);
        float step = paper.ZoneSize.x + CounterGap;
        Vector3 At(int k) => Rest(paper, pickUp + RestRight * (((k + 1) / 2) * (k % 2 == 1 ? 1 : -1) * step), false);
        return At(DeskZones.FirstClear(k => DeskLocal(At(k)), 0, EjectTries, TakenRects(paper, false), paper.ZoneSize.x, paper.ZoneSize.y, CounterGap));
    }

    /// <summary>The room kept between two papers handed over on the counter (metres).</summary>
    private const float CounterGap = 0.005f;

    /// <summary>The decision (<paramref name="decision"/>): a drag is cancelled, then every paper still on the desk goes back (a running scan is cancelled) wearing the verdict's ink mark (DeskDocument.ShowVerdict, APPROVED or DENIED; not when the player stamped the passport: their mark is the verdict's; none for a detention), slides inert and out of the raycast to the traveller's side and is destroyed.</summary>
    public void EndCase(DeskStamp decision)
    {
        if (_state == null)
            return;
        bool stamped = stamps != null && stamps.HasVerdict;
        if (stamps != null)
            stamps.EndCase();
        SendBack(stamped || decision == DeskStamp.Detained ? DeskStamp.None : decision);
    }

    /// <summary>Every paper on the desk goes back to the traveller (the state's papers all returned; no paper is left in a machine, the scanner's lid lets go), inked with <paramref name="ink"/> (None: no ink), inert, sliding to the hand-over point, then destroyed; DeskEvents.CaseEnded says so.</summary>
    private void SendBack(DeskStamp ink)
    {
        _arrivals.Clear();
        _state.ReturnAll();
        _waiting.Clear();
        _docks.Clear();
        if (hardware != null)
            hardware.EndCase();
        if (scanner != null)
        {
            scanner.Sweep(-1f);
            scanner.HoldOpen(false);
            scanner.SetNear(false);
        }
        foreach (DeskDocument paper in _papers)
        {
            if (paper == null)
                continue;

            DeskDocument leaving = paper;
            leaving.Clicked -= HandlePaperClicked;
            leaving.SetLive(false, false, false);
            leaving.SetZone(DeskZone.Counter, false);
            if (ink != DeskStamp.None && stamps != null)
                leaving.ShowVerdict(stamps.Impression(ink == DeskStamp.Approved));
            leaving.Carry(Way(leaving.CarriedFrom, handOverPoint.position, Grow(leaving)), leaving.transform.rotation, config.paperSlideSeconds, () => Destroy(leaving.gameObject));
        }

        _papers.Clear();
        ResetStack();
        _dragged = -1;
        SlipLeavesWithPapers();
        ShowCounter();
        RefreshHint();
        DeskEvents.RaiseCaseEnded();
    }

    /// <summary>Allows the papers on the desk input or not (BoothCoordinator: BoothRules.PapersLive); remembered for papers handed over later. Papers not allowed take no raycasts (spec R38); a drag running when they lose it is cut short (DeskDraggable: the paper slides back).</summary>
    public void SetPapersLive(bool live)
    {
        _live = live;
        foreach (DeskDocument paper in _papers)
            if (paper != null)
                ApplyLive(paper);
        if (_slip != null)
            ApplyLive(_slip);
    }

    /// <summary>Inspect mode on or off (BoothCoordinator, from DeskInspect): every value on the papers tints as comparable and a left-click picks one; off, a click never compares.</summary>
    public void SetInspecting(bool inspecting)
    {
        _inspecting = inspecting;
        if (hardware != null)
            hardware.SetInspecting(inspecting);
        foreach (DeskDocument paper in _papers)
            if (paper != null)
                paper.SetInspecting(inspecting);
    }

    /// <summary>A right-click or Esc mid-drag (ControlRules.BackOut, when the hold registry holds nothing else): the drag is cancelled and the paper slides back to where it was picked up; false when nothing is dragged.</summary>
    public bool CancelDrag()
    {
        if (_slipHeld && _slip != null)
        {
            _slip.Drag.Cancel();
            return true;
        }
        if (_dragged < 0 || _dragged >= _papers.Count || _papers[_dragged] == null)
            return false;
        _papers[_dragged].Drag.Cancel();
        return true;
    }

    /// <summary>Where the box of document <paramref name="document"/>'s row <paramref name="rowIndex"/> is on its paper, as world bounds (a match line meets it there); false when the paper is not on the desk or prints no such box.</summary>
    public bool TryFieldBounds(int document, int rowIndex, out Bounds bounds)
    {
        bounds = default;
        DeskDocument paper = document >= 0 && document < _papers.Count ? _papers[document] : null;
        return paper != null && paper.TryBoundsOf(paper.SlotOfRow(rowIndex), out bounds);
    }

    /// <summary>Marks the box of document <paramref name="document"/>'s row <paramref name="rowIndex"/> as a clear mistake found, in <paramref name="colour"/>, for the rest of the case (the desk-first redesign, item 11: "highlight clear mistakes"); nothing when the paper is not on the desk.</summary>
    public void MarkField(int document, int rowIndex, Color colour)
    {
        DeskDocument paper = document >= 0 && document < _papers.Count ? _papers[document] : null;
        if (paper != null)
            paper.SetMarked(paper.SlotOfRow(rowIndex), colour);
    }

    /// <summary>A left-click on a document (PaperClicks): in inspect mode a value is picked; otherwise the document comes to the top of the stack, in that frame, and nothing else (Saleh's D1 and R6: no move, no size, no tilt).</summary>
    private void HandlePaperClicked(DeskDocument paper, int slot)
    {
        if (_state == null || !_state.CanDrag(paper.Index))
            return;

        switch (PaperClicks.Decide(_inspecting, slot >= 0 && slot < paper.SlotCount))
        {
            case PaperClickAction.Pick:
                FieldPicked?.Invoke(paper.Index, paper.FieldAt(slot), paper.SlotHighlight(slot));
                break;
            case PaperClickAction.Front:
                _stack.BringToFront(paper.Index);
                ApplyStack();
                if (deskView != null)
                    deskView.ClickIn(); // D81: a click on a paper in the office view takes the camera to the desk view
                break;
        }
    }

    /// <summary>A document dropped on the desk: it counts as read (the day-1 note goes; the steps' "read"). The camera does not move (D82: papers move in the office view; a click on the desk takes the view down).</summary>
    private void Read(DeskDocument paper)
    {
        _readsToday++;
        RefreshHint();
        PaperExamined?.Invoke(paper.Index);
    }

    /// <summary>A drag begins: the dragged paper lifts above the stack (and is drawn above every prop: DeskDocument, HeldOnTop). Its pick-up position is where it lies now (DeskDraggable), so DeskPapers is told (Lift): a paper waiting beside the busy scanner, lifted and let go by a cancel, comes back there once scanned, in the desk's zone, not to the counter it was first picked up from.</summary>
    private void HandleDragBegan(DeskDraggable drag)
    {
        DeskDocument paper = drag.GetComponent<DeskDocument>();
        _dragged = paper.Index;
        _held.PickUp();
        if (_state != null)
            _state.Lift(paper.Index);
        MeasureMachines();
        ApplyStack();
        ShowCounter();
    }

    /// <summary>
    /// The dragged paper follows the pointer. Its size changes only as the
    /// pointer crosses the counter's edge, under the cursor (PaperSizes): it
    /// takes the counter's size over the counter when it could lie there (a
    /// counter paper, or any paper once the passport carries its verdict: a
    /// drop there hands the papers back), else it keeps its desk size (a drop
    /// there is refused). With its footprint's centre over a machine (DockAt,
    /// the dock a release there goes to) it shows at its desk size whatever
    /// the pointer, the size it lies at if the machine refuses or queues it.
    /// Over the counter the counter's strip lights; near the scanner its lid
    /// opens.
    /// </summary>
    private void HandleDragged(DeskDraggable drag, Vector3 point)
    {
        DeskZone under = ZoneAt(point);
        // The scanner's lid opens for a paper dragged near it (ScannerLid), in the reading view only (DeskTools: the office view's machines do not respond).
        scanner.SetNear(DeskTools.Live && !_scanners.Hidden && scanner.Near(point));
        DeskDocument paper = drag.GetComponent<DeskDocument>();
        if (paper != null && _state != null)
        {
            Vector3 at = paper.transform.position;
            bool overMachine = PaperSizes.MachineMayTake(under, stamps != null && stamps.HasVerdict) && DockAt(PaperFootprint(paper, at), at.y) != null;
            DeskZone sized = PaperSizes.HeldZone(under, _state.ZoneOf(paper.Index), stamps != null && stamps.HasVerdict, overMachine);
            if (paper.Zone != sized)
                paper.SetZone(sized, false);
        }
        if (_overCounter != (under == DeskZone.Counter))
        {
            _overCounter = under == DeskZone.Counter;
            ShowCounter();
        }
    }

    /// <summary>
    /// DeskPapers decides the drop. The dock is the one under the paper's
    /// footprint's centre (not the pointer: BUG-6): the chip reader reads a
    /// paper it takes; the scanner scans it (or, busy, it waits beside it).
    /// Refused (a machine that does not take it, or before the verdict a desk
    /// paper on the counter, with the note "Stamp the passport first"), it
    /// shakes in place and rests just clear of what refused it. Any paper on
    /// the counter once the passport carries its verdict hands the papers back.
    /// Whatever the outcome, the paper takes the size of the zone it then lies
    /// in, which is the size it was held at (PaperSizes.ZoneAfterDrop and
    /// HeldZone): a counter paper refused or queued at a machine lies on the
    /// desk beside it, a desk paper; only a paper going into a machine (its
    /// docked size) or back to the traveller differs.
    /// Otherwise it stays where it was released, in the zone it was dropped in
    /// (DropResolver: moved only if part of it would lie out of view or under
    /// a prop); on the desk it is read and the reading view comes. It goes on
    /// top either way, its lift settling there.
    /// </summary>
    private void HandleDragEnded(DeskDraggable drag, Vector3 released)
    {
        DeskDocument paper = drag.GetComponent<DeskDocument>();
        int index = paper.Index;
        _dragged = -1;
        _overCounter = false;
        scanner.SetNear(false);
        ShowCounter();
        DeskZone zone = ZoneAt(released);
        bool verdict = stamps != null && stamps.HasVerdict;
        _stack.BringToFront(index);
        // Judged where its root lies once its size ends its ease, the held point under the pointer (FOLD-01 round 4, G4).
        Vector3 at = paper.SettledRoot;

        // A machine takes only its documents (MachineIntake; Saleh's 1018a playtest): the chip reader a chip card
        // in its slot or a passport on its pad, the scanner any case paper on its bed; anything else is refused.
        // A stamped passport released over the counter is handed back, whatever machine its footprint overlaps (PaperSizes.MachineMayTake).
        IPaperDock dock = PaperSizes.MachineMayTake(zone, verdict) ? DockAt(PaperFootprint(paper, at), at.y) : null;
        if (dock != null && dock.Machine == DeskMachine.ChipReader)
        {
            // Off the scanner: a paper that waited beside it leaves the feed, as any drop off the scanner (DeskPapers.LeaveFeed).
            _state.LeaveFeed(index);
            _waiting.Remove(index);
            MachineDock where = MachineIntake.Dock(dock.Machine, FeedOf(paper));
            if (where == MachineDock.Refused || hardware.ReaderBusy || _docks.Busy(DeskMachine.ChipReader))
                RefuseAt(paper, dock, at, zone);
            else
                ReadOnReader(paper, dock, where, drag.PickUpPosition);
            ApplyStack(index);
            return;
        }

        DeskZone before = _state.ZoneOf(index);
        DropOutcome outcome = _state.Drop(index, dock != null && OnScanner(at), zone, verdict);
        if (outcome != DropOutcome.Queued)
            _waiting.Remove(index);
        // The one size it takes after the release: the zone it lies in (PaperSizes.ZoneAfterDrop; DeskPapers records the same zone).
        DeskZone lies = PaperSizes.ZoneAfterDrop(outcome, zone, before);
        switch (outcome)
        {
            case DropOutcome.HandsBack:
                ApplyStack(index);
                stamps.HandBack();
                return;
            case DropOutcome.Scanning:
                paper.SetZone(lies, false);
                StartScan(paper);
                break;
            case DropOutcome.Queued:
                // Drop and go: it waits on the desk beside the busy scanner (so at its desk size, never on the counter) and feeds through at its turn.
                _waiting.Add(index);
                paper.SetZone(lies, false);
                LayDown(paper, Rest(paper, at, true), at);
                break;
            case DropOutcome.NotStamped:
                if (stamps != null)
                    stamps.Note("stamp.refused.handBackFirst");
                paper.SetZone(lies, false);
                paper.Shake();
                LayDown(paper, Rest(paper, at, true), at);
                break;
            case DropOutcome.Refused:
                paper.SetZone(lies, false);
                paper.Shake();
                LayDown(paper, Rest(paper, at, false), at);
                break;
            default:
                paper.SetZone(lies, false);
                LayDown(paper, Rest(paper, at, false), at);
                if (lies == DeskZone.Desk)
                    Read(paper);
                break;
        }
        ApplyStack(index);
        RefreshHint();
    }

    /// <summary>
    /// A paper dropped on the chip reader that takes it (<paramref name="where"/>:
    /// a card into the slot, a passport onto the pad): inert meanwhile and the
    /// reader's (MachineOccupancy), it shrinks to its docked size (a passport
    /// to fit the pad: DockFit) as it is carried over the casing and docked at
    /// the dock's height and angle (DockPath; upright to the player on the
    /// pad), read (ChipReader's cycle), and carried back out (out of the slot,
    /// or up off the pad) over the casing to where it rests near
    /// <paramref name="back"/> (where it was picked up), keeping its docked
    /// size until it is clear (BUG-24).
    /// </summary>
    private void ReadOnReader(DeskDocument paper, IPaperDock dock, MachineDock where, Vector3 back)
    {
        int index = paper.Index;
        CaseDocument doc = index >= 0 && index < _documents.Count ? _documents[index] : null;
        _docks.Dock(index, DeskMachine.ChipReader);
        paper.SetDocked(true, DockScale(paper, where));
        ApplyLive(paper);
        (Vector3 way, float depth) slot = dock.Slot;
        float half = paper.DockedSize.y / 2f, inside = Mathf.Min(slot.depth, 2f * half * config.slotInsertShare);
        Vector3 mouth = DockedRoot(paper, dock.DockPoint(where), where);
        Vector3 from = paper.CarriedFrom;
        List<Vector3> path = where == MachineDock.Slot
            ? Points(DockPath.Into(Tuple(from), Tuple(mouth), slot.way.x, slot.way.z, half, inside, dock.Casing, Casings(), Grow(paper), config.dockClearance))
            : Points(DockPath.OnTo(Tuple(from), Tuple(mouth), Casings(), Grow(paper), config.dockClearance));
        paper.Carry(path, dock.DockFacing(where), WaySeconds(from, path), () =>
        {
            void Out()
            {
                if (!_papers.Contains(paper))
                    return;
                Vector3 home = EjectRest(paper, back);
                Vector3 at = paper.CarriedFrom;
                List<Vector3> outWay = where == MachineDock.Slot
                    ? Points(DockPath.OutOf(Tuple(mouth), slot.way.x, slot.way.z, half, inside, dock.Casing, Tuple(home), Casings(), Grow(paper), config.dockClearance))
                    : Way(at, home, Grow(paper));
                paper.Carry(outWay, Upright, WaySeconds(at, outWay), () => Undock(paper), () => _docks.Leave(index));
                ApplyLive(paper);
            }
            if (doc == null || !hardware.Read(paper, doc.fields, Out))
                Out();
        }, () => _docks.Leave(index));
    }

    /// <summary>The scale <paramref name="paper"/> lies at docked <paramref name="where"/>: its counter size, a passport on the chip reader's pad no wider or deeper than the pad (DockFit, DeskConfigSO.padOverhang).</summary>
    private float DockScale(DeskDocument paper, MachineDock where)
    {
        if (where != MachineDock.Pad || hardware == null || hardware.Reader == null)
            return paper.DockScale;
        Vector2 pad = hardware.Reader.PadExtents(_viewRight, _viewForward);
        return DockFit.Scale(paper.Size.x, paper.Size.y, pad.x, pad.y, paper.DockScale, config.padOverhang);
    }

    /// <summary>
    /// A paper the machine under it will not take (MachineIntake: a paper
    /// with no chip at the chip reader, or the reader busy with another):
    /// the machine says no (IPaperDock.Refuse: the reader's FAULT lamp blinks
    /// with its fault buzz), the paper shakes in place and rests just clear of
    /// the machine (DropResolver, the machine among the obstacles), never
    /// flying back and never through the casing. It lies on the desk beside
    /// the machine, never on the counter, so it takes the desk's zone and keeps
    /// the desk size it was held at over the machine (PaperSizes.ZoneAfterDrop:
    /// a counter paper too; released over <paramref name="released"/>).
    /// </summary>
    private void RefuseAt(DeskDocument paper, IPaperDock dock, Vector3 at, DeskZone released)
    {
        dock.Refuse();
        paper.Shake();
        DeskZone lies = PaperSizes.ZoneAfterDrop(DropOutcome.MachineRefused, released, _state.ZoneOf(paper.Index));
        _state.Lay(paper.Index, lies);
        paper.SetZone(lies, false);
        LayDown(paper, Rest(paper, at, true), at);
        RefreshHint();
    }

    // ---------------- The machines' docks (Saleh's 1018a playtest: "the correct elevation and orintation") ----------------

    /// <summary>The machines a paper can be fed to today (IPaperDock): the scanner, from its day; the chip reader, from its.</summary>
    private IEnumerable<IPaperDock> Docks()
    {
        if (scanner != null && !_scanners.Hidden && scanner.OnDesk)
            yield return scanner;
        IPaperDock reader = hardware != null ? hardware.ReaderDock : null;
        if (reader != null && reader.OnDesk)
            yield return reader;
    }

    /// <summary>
    /// The machine a thing with footprint <paramref name="world"/> (world x, z;
    /// its root's height <paramref name="y"/>) drops on, or null
    /// (DropResolver.DockOf): the machine whose drop area holds the
    /// footprint's centre, not the pointer, the chip reader first (it stands
    /// clear of the scanner). The machines are the ones Docks() lists, listed
    /// here without an enumerator: a held paper asks every frame
    /// (HandleDragged).
    /// </summary>
    private IPaperDock DockAt(DeskRect world, float y)
    {
        // The machines take a paper or refuse the folder in the reading view only (Saleh's playtest of 2026-10-28, point 11:
        // "flashlight and other machiences should only be usable on overhead camera"); in the office view a drop on one lies on
        // the desk beside it (the keep-outs) and, a paper, brings the reading view.
        if (!DeskTools.Live)
            return null;
        _dockOrder.Clear();
        IPaperDock reader = hardware != null ? hardware.ReaderDock : null;
        if (reader != null && reader.OnDesk)
            _dockOrder.Add(reader);
        if (scanner != null && !_scanners.Hidden && scanner.OnDesk)
            _dockOrder.Add(scanner);
        _dockY = y;
        _holdsCentre ??= (d, x, z) => d.Contains(new Vector3(x, _dockY, z));
        int i = DropResolver.DockOf(world, _dockOrder, _holdsCentre);
        return i >= 0 ? _dockOrder[i] : null;
    }

    /// <summary>The machines a drop is tried against, in DockAt's order (DockAt's buffer: no allocation per drop).</summary>
    private readonly List<IPaperDock> _dockOrder = new List<IPaperDock>();

    /// <summary>The height DockAt tries the footprint's centre at.</summary>
    private float _dockY;

    /// <summary>DockAt's test, made once: the dock's drop area holds the world point (x, _dockY, z).</summary>
    private Func<IPaperDock, float, float, bool> _holdsCentre;

    /// <summary>The footprint (world x, z) of <paramref name="paper"/> lying with its root at <paramref name="at"/> at its zone's size: its centre is its root.</summary>
    private DeskRect PaperFootprint(DeskDocument paper, Vector3 at)
    {
        paper.RestCorners(at, _corners);
        return WorldFootprint(_corners);
    }

    /// <summary>The machines' casings today, measured for every way across the desk.</summary>
    private readonly List<MachineBox> _casings = new List<MachineBox>();

    /// <summary>
    /// Measures the machines now (Docks): their casings for the ways over them,
    /// and their footprints in the desk's obstacle registry (DeskObstacles:
    /// the scanner as high as its open lid's sweep, the chip reader; the UV
    /// torch's cradle until TOOLS registers its own): what a resting paper
    /// keeps clear of and a held one is drawn above.
    /// </summary>
    private void MeasureMachines()
    {
        _casings.Clear();
        float desk = surface != null ? surface.transform.position.y : 0f;
        bool scannerOn = false, readerOn = false;
        foreach (IPaperDock dock in Docks())
        {
            MachineBox box = dock.Casing;
            _casings.Add(box);
            if (dock.Machine == DeskMachine.Scanner)
            {
                scannerOn = true;
                DeskObstacles.Desk.Register(ScannerObstacle, WorldFootprint(Corners(box, desk)), scanner.LidSweepTop - desk);
            }
            else
            {
                readerOn = true;
                DeskObstacles.Desk.Register(ReaderObstacle, WorldFootprint(Corners(box, desk)), box.Top - desk);
            }
        }
        if (!scannerOn)
            DeskObstacles.Desk.Unregister(ScannerObstacle);
        if (!readerOn)
            DeskObstacles.Desk.Unregister(ReaderObstacle);
        if (hardware != null && hardware.TryTorchFootprint(out Vector3[] cradle))
            DeskObstacles.Desk.Register(TorchObstacle, WorldFootprint(cradle), 0f);
        else
            DeskObstacles.Desk.Unregister(TorchObstacle);
    }

    /// <summary>The casings, measured now.</summary>
    private List<MachineBox> Casings()
    {
        MeasureMachines();
        return _casings;
    }

    /// <summary>The world x, z bounds of <paramref name="corners"/> (DeskObstacles' frame). An array, so no enumerator is made: a held paper's footprint is taken every frame (HandleDragged).</summary>
    private static DeskRect WorldFootprint(Vector3[] corners)
    {
        float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
        foreach (Vector3 c in corners)
        {
            minX = Mathf.Min(minX, c.x);
            maxX = Mathf.Max(maxX, c.x);
            minZ = Mathf.Min(minZ, c.z);
            maxZ = Mathf.Max(maxZ, c.z);
        }
        return new DeskRect((minX + maxX) / 2f, (minZ + maxZ) / 2f, maxX - minX, maxZ - minZ);
    }

    /// <summary>The held ratio for a thing on the desk at height <paramref name="deskY"/> seen through <paramref name="eye"/> (HeldOnTop.Ratio: in front of every registered obstacle and of every swept box of the desk's slide-in at its peak (DeskLayout.SweptPeak: a machine that slides out after the drag began never passes through it; DESK-V3, DESK-HOMES 6), at least DeskConfigSO.heldClearance high).</summary>
    private float HeldRatio(Camera eye, float deskY)
    {
        if (eye == null || config == null)
            return 1f;
        float clear = Mathf.Max(Mathf.Max(DeskObstacles.Desk.MaxHeight, DeskLayout.SweptPeak()), config.heldClearance);
        return HeldOnTop.Ratio(eye.transform.position.y - deskY, clear, config.heldLeastRatio);
    }

    /// <summary>Half <paramref name="paper"/>'s diagonal as it shows (metres): how far its corners reach from its root.</summary>
    private static float Grow(DeskDocument paper) => paper.ShownSize.magnitude / 2f;

    /// <summary>What <paramref name="paper"/> is to a machine (MachineIntake): a case paper, carrying a chip or not, a card or not.</summary>
    private MachineFeed FeedOf(DeskDocument paper) =>
        new MachineFeed(true, hardware != null && hardware.CarriesChip(paper.Index), paper.Kind == PaperKind.Card);

    /// <summary>
    /// Where <paramref name="paper"/>'s root lies docked at
    /// <paramref name="point"/> (the bed's or the pad's top, or the slot's
    /// mouth): its bottom on the bed or the pad, or its middle at the slot's
    /// height (its face lies its thickness and a hair over its root while
    /// docked: ApplyStack).
    /// </summary>
    private static Vector3 DockedRoot(DeskDocument paper, Vector3 point, MachineDock where) =>
        where == MachineDock.Slot ? point - Vector3.up * (paper.Thickness / 2f + DockGap) : point;

    /// <summary>How far a docked paper's bottom lies over its bed (metres): clear of it for the depth buffer.</summary>
    private const float DockGap = 0.0005f;

    /// <summary>The paper is clear of its machine again (its carry out has landed): it leaves the machine's hold, eases back to its zone's size, comes to the top of the stack and takes input.</summary>
    private void Undock(DeskDocument paper)
    {
        _docks.Leave(paper.Index);
        paper.SetDocked(false);
        _stack.BringToFront(paper.Index);
        ApplyStack();
        ApplyLive(paper);
    }

    /// <summary>A scanned paper comes off the bed to <paramref name="rest"/>, upright, over the casing, eased in and out over the whole way and growing to its rest size in step with it (scanner-eject: the desk's spring threw it across in two frames, and it grew only on the mat), still docked until it lands (Undock). It is handed off (MachineOccupancy.HandOff): still the scanner's until it lands, but the bed is free, so the Auto-Feed's next paper docks the next frame.</summary>
    private void CarryOut(DeskDocument paper, Vector3 rest)
    {
        int index = paper.Index;
        _docks.HandOff(index);
        Vector3 from = paper.CarriedFrom;
        List<Vector3> way = Way(from, rest, Grow(paper));
        float seconds = WaySeconds(from, way);
        paper.GrowOutOfDock(seconds);
        paper.Carry(way, Upright, seconds, () => Undock(paper), () => _docks.Leave(index), true);
        ApplyLive(paper);
    }

    /// <summary>The way from <paramref name="from"/> to <paramref name="to"/> over every casing it comes over (DockPath.Over), as world points after the start.</summary>
    private List<Vector3> Way(Vector3 from, Vector3 to, float grow) => Points(DockPath.Over(Tuple(from), Tuple(to), Casings(), grow, config.dockClearance));

    /// <summary>A way's seconds: the desk's slide for a straight way, else its length at dockSpeed (never quicker than the slide).</summary>
    private float WaySeconds(Vector3 from, List<Vector3> way)
    {
        if (way.Count <= 1)
            return config.paperSlideSeconds;
        float length = 0f;
        Vector3 at = from;
        foreach (Vector3 p in way)
        {
            length += Vector3.Distance(at, p);
            at = p;
        }
        return DeskCarry.Seconds(length, config.dockSpeed, config.paperSlideSeconds);
    }

    private static (float x, float y, float z) Tuple(Vector3 v) => (v.x, v.y, v.z);

    /// <summary>A way's points after its start, as world points.</summary>
    private static List<Vector3> Points(List<(float x, float y, float z)> way)
    {
        var points = new List<Vector3>(Mathf.Max(0, way.Count - 1));
        for (int i = 1; i < way.Count; i++)
            points.Add(new Vector3(way[i].x, way[i].y, way[i].z));
        return points;
    }

    /// <summary>
    /// A drag cut short (cancelled by a right-click, Esc or a view key, the
    /// focus lost, or the paper disabled mid-drag: its input taken away, or the
    /// case torn down, so no release comes): a paper still on the desk takes
    /// its zone's size again and slides back to where it was picked up, on
    /// top; a paper already given back is left to the teardown. Nothing is
    /// committed (no hand-back, no scan).
    /// </summary>
    private void HandleDragCancelled(DeskDraggable drag)
    {
        DeskDocument paper = drag.GetComponent<DeskDocument>();
        _dragged = -1;
        scanner.SetNear(false);
        _overCounter = false;
        ShowCounter();
        if (paper == null || _state == null || !_state.CanDrag(paper.Index))
            return;

        paper.SetZone(_state.ZoneOf(paper.Index), false);
        _stack.BringToFront(paper.Index);
        MoveTo(paper, Rest(paper, drag.PickUpPosition, false));
        ApplyStack(paper.Index);
    }

    /// <summary>The zone a point on the desk lies in: the counter's strip, else the desk.</summary>
    private DeskZone ZoneAt(Vector3 point) => counter != null && counter.Contains(point) ? DeskZone.Counter : DeskZone.Desk;

    /// <summary>The counter shows while a traveller's papers are on the desk, "▲ HAND BACK ▲" once the passport carries its verdict, lit while a dragged paper's pointer is over it.</summary>
    private void ShowCounter()
    {
        if (counter != null)
            counter.Show(_papers.Count > 0, stamps != null && stamps.HasVerdict, _overCounter, _dragged >= 0);
    }

    /// <summary>
    /// Where <paramref name="paper"/>, about to lie with its root at
    /// <paramref name="at"/> at its zone's size, rests (RestOf, in the
    /// desk's frame): <paramref name="at"/> itself unless part of it would lie
    /// outside the desk or (a desk paper) what the reading view shows, over a
    /// machine or an object standing on the desk (a desk paper), in the area
    /// the scanner hides from the camera, or (<paramref name="offCounter"/>: a
    /// desk paper refused there) on the counter; then the nearest place clear
    /// of them.
    /// </summary>
    private Vector3 Rest(DeskDocument paper, Vector3 at, bool offCounter)
    {
        if (surface == null)
            return at;
        paper.RestCorners(new Vector3(at.x, surface.transform.position.y, at.z), _corners);
        Vector3 rest = RestOf(InViewFrame(_corners), at, offCounter, paper.Zone == DeskZone.Desk, "paper");
        return new Vector3(rest.x, at.y, rest.z);
    }

    /// <summary>
    /// Fills _keepOut with what a thing on the desk may not lie over (RestOf's
    /// list; _sources names each while the QA rig traces). <paramref name="feed"/>
    /// (a held paper): in the reading view the scanner and the chip reader, each only
    /// when it takes that paper (MachineIntake), and the scanner's clearance with the
    /// scanner, are left out, so a held paper can reach a machine that takes it.
    /// </summary>
    private void FillKeepOuts(bool onDesk, bool offCounter, MachineFeed? feed)
    {
        MeasureMachines();
        bool trace = DropTrace.On;
        bool docks = feed != null && DeskTools.Live;
        _sources.Clear();
        _keepOut.Clear();
        DeskObstacles.Desk.Footprints(_footprints, _ids, _heights);
        for (int i = 0; i < _footprints.Count; i++)
        {
            if (docks && ((_ids[i] == ScannerObstacle && MachineIntake.Accepts(DeskMachine.Scanner, feed.Value)) || (_ids[i] == ReaderObstacle && MachineIntake.Accepts(DeskMachine.ChipReader, feed.Value))))
                continue;
            _keepOut.Add(InViewFrame(WorldCorners(_footprints[i], surface.transform.position.y)));
            if (trace)
                _sources.Add($"desk:{_ids[i]} h{_heights[i]:0.000}");
        }
        if (onDesk && DeskLayout.Bound)
        {
            // DESK-PLAN's objects in the desk's frame (x right, y away from the chair), each at its own footprint.
            DeskLayout.Standing(_footprints, _ids, _heights);
            for (int i = 0; i < _footprints.Count; i++)
            {
                _keepOut.Add(InViewFrame(FrameCorners(_footprints[i])));
                if (trace)
                    _sources.Add($"prop:{_ids[i]} h{_heights[i]:0.000}");
            }
        }
        if (!(docks && MachineIntake.Accepts(DeskMachine.Scanner, feed.Value)) && scanner != null && !_scanners.Hidden && scanner.OnDesk)
        {
            _keepOut.Add(ScannerClearance.Blocked(InViewFrame(scanner.Corners()), _scannerShadow));
            if (trace)
                _sources.Add("scannerClearance");
        }
        if (offCounter && counter != null && counter.TryNearEdge(out float near))
        {
            _keepOut.Add(new DeskRect(0f, near + CounterKeepOut / 2f, CounterKeepOut, CounterKeepOut));
            if (trace)
                _sources.Add("counter");
        }
    }

    /// <summary>
    /// Where a thing whose footprint is <paramref name="footprint"/> (the
    /// rest's frame) with its root at <paramref name="at"/> rests
    /// (DropResolver.Rest; a paper and the rulebook folder alike; FOLD-01,
    /// Saleh's playtest of 2026-10-28, point 4, "You move the folder and it
    /// snaps somewhere else", and Papers, Please: a thing let go lies where it
    /// is let go). It stays where it is let go. It moves only off what it may
    /// not lie over, and then the least it can, eased (the carry):
    /// <list type="bullet">
    /// <item>out of what the reading view shows or off the desk (RestArea;
    /// <paramref name="onDesk"/>: the view and the back step count for a
    /// thing on the desk);</item>
    /// <item>off a machine or an object standing on the desk that would draw
    /// through it: DOC-HANDLE's registry (the machines' casings, the torch's
    /// cradle) and, <paramref name="onDesk"/>, DESK-PLAN's (DETAIN, the stamp
    /// rack, the sign, the bell, the pocket, the painted trays ...: each at
    /// its own footprint, DeskLayout.Standing), and the area the scanner
    /// hides from the office camera (the desk-first redesign, item 4);</item>
    /// <item><paramref name="offCounter"/>: off the counter (a desk paper
    /// refused there).</item>
    /// </list>
    /// A slider's swept strip is not among them: the slider stops short of a
    /// resting paper (MachineSlideIn). Papers over papers and the folder over
    /// papers are allowed, as in Papers, Please.
    /// </summary>
    private Vector3 RestOf(DeskRect footprint, Vector3 at, bool offCounter, bool onDesk, string what)
    {
        FillKeepOuts(onDesk, offCounter, null);
        bool trace = DropTrace.On;
        DeskRect area = RestArea(footprint, onDesk);
        (float x, float y) = DropResolver.Rest(footprint, area, _keepOut);
        if (trace)
            Trace(what, footprint, area, x, y, at.y);
        if (Mathf.Approximately(x, footprint.CentreX) && Mathf.Approximately(y, footprint.CentreY))
            return at;
        return at + RestRight * (x - footprint.CentreX) + RestForward * (y - footprint.CentreY);
    }

    /// <summary>RestOf's buffers: each registry entry's id and height, and each keep-out's source (filled only while the QA rig traces: DropTrace).</summary>
    private readonly List<string> _ids = new List<string>();
    private readonly List<float> _heights = new List<float>();
    private readonly List<string> _sources = new List<string>();

    /// <summary>The reading view's four corners on the desk (the rest's frame: near left, near right, far left, far right) as RestArea last took them (DropResolver.Area's buffer; the QA rig's trace reads them), and the surface's clamp area (only while the QA rig traces).</summary>
    private readonly (float x, float y)[] _viewCorners = new (float, float)[4];
    private DeskRect _traceClamp;

    /// <summary>Records this rest for the QA rig (DropTrace.On only): what was let go (its root at <paramref name="rootY"/>), its footprint, the area, every keep-out with its source and the rest.</summary>
    private void Trace(string what, DeskRect footprint, DeskRect area, float x, float y, float rootY)
    {
        Vector3 origin = surface.transform.position;
        var entry = new DropTrace
        {
            What = what, Frame = Time.frameCount, Footprint = footprint, Area = area, RestX = x, RestY = y,
            Origin = new Vector3(origin.x, rootY, origin.z), Right = RestRight, Forward = RestForward, SurfaceY = origin.y, Clamp = _traceClamp,
        };
        for (int i = 0; i < 4; i++)
            entry.View[i] = _viewCorners[i];
        for (int i = 0; i < _keepOut.Count; i++)
            entry.KeepOut.Add((i < _sources.Count ? _sources[i] : "?", _keepOut[i], true));
        DropTrace.Entries.Add(entry);
    }

    /// <summary>How large the counter's keep-out is (metres, every way past its near edge): far more than the desk.</summary>
    private const float CounterKeepOut = 100f;

    /// <summary>
    /// The area a resting thing (its <paramref name="footprint"/>, the rest's
    /// frame) lies wholly inside: the desk's (its centre anywhere a drag may
    /// take it: DeskSurface's clamp area, grown by its size). A thing on the
    /// desk (<paramref name="onDesk"/>) also lies wholly on the desk, short of
    /// the back step (DeskLayout.TryBackStep: the counter row stands on it,
    /// and its front draws through a paper laid across it; FOLD-01, the folder
    /// let go with its top over DETAIN), and wholly in what the reading view
    /// shows (DeskConfigSO.restViewport: BUG-6). Where those leave nothing,
    /// the desk's alone.
    /// </summary>
    private DeskRect RestArea(DeskRect footprint, bool onDesk)
    {
        DeskRect clamp = InViewFrame(surface.Corners());
        var desk = new DeskRect(clamp.CentreX, clamp.CentreY, clamp.Width + footprint.Width, clamp.Height + footprint.Height);
        if (DropTrace.On)
        {
            _traceClamp = clamp;
            for (int i = 0; i < 4; i++)
                _viewCorners[i] = (0f, 0f);
        }
        if (!onDesk)
            return desk;
        float step = DeskLayout.TryBackStep(out float stepY) ? InViewFrame(new[] { DeskLayout.Frame.Point(new Vector2(0f, stepY)) }).CentreY : float.PositiveInfinity;
        Rect v = config.restViewport;
        float h = surface.transform.position.y;
        if (deskView == null || !deskView.TryViewPoint(new Vector2(v.xMin, v.yMin), h, out Vector3 bl, true) || !deskView.TryViewPoint(new Vector2(v.xMax, v.yMin), h, out Vector3 br, true)
            || !deskView.TryViewPoint(new Vector2(v.xMin, v.yMax), h, out Vector3 tl, true) || !deskView.TryViewPoint(new Vector2(v.xMax, v.yMax), h, out Vector3 tr, true))
            return DropResolver.Area(desk, step, null);
        DeskRect a = InViewFrame(new[] { bl }), b = InViewFrame(new[] { br }), c = InViewFrame(new[] { tl }), d = InViewFrame(new[] { tr });
        _viewCorners[0] = (a.CentreX, a.CentreY);
        _viewCorners[1] = (b.CentreX, b.CentreY);
        _viewCorners[2] = (c.CentreX, c.CentreY);
        _viewCorners[3] = (d.CentreX, d.CentreY);
        return DropResolver.Area(desk, step, _viewCorners);
    }

    /// <summary>The four world corners of a rectangle in the desk's frame (DeskLayout.Frame), into a reused buffer.</summary>
    private Vector3[] FrameCorners(DeskRect frame)
    {
        float hx = frame.Width / 2f, hy = frame.Height / 2f;
        DeskFrame f = DeskLayout.Frame;
        _frameCorners[0] = f.Point(new Vector2(frame.CentreX - hx, frame.CentreY - hy));
        _frameCorners[1] = f.Point(new Vector2(frame.CentreX + hx, frame.CentreY - hy));
        _frameCorners[2] = f.Point(new Vector2(frame.CentreX - hx, frame.CentreY + hy));
        _frameCorners[3] = f.Point(new Vector2(frame.CentreX + hx, frame.CentreY + hy));
        return _frameCorners;
    }

    /// <summary>FrameCorners' buffer.</summary>
    private readonly Vector3[] _frameCorners = new Vector3[4];

    /// <summary>The four corners of a world x, z footprint at height <paramref name="y"/>.</summary>
    private static Vector3[] WorldCorners(DeskRect footprint, float y)
    {
        float hx = footprint.Width / 2f, hz = footprint.Height / 2f;
        return new[]
        {
            new Vector3(footprint.CentreX - hx, y, footprint.CentreY - hz), new Vector3(footprint.CentreX + hx, y, footprint.CentreY - hz),
            new Vector3(footprint.CentreX - hx, y, footprint.CentreY + hz), new Vector3(footprint.CentreX + hx, y, footprint.CentreY + hz),
        };
    }

    /// <summary>The footprint on the desk (the rest's frame) of everything drawn under <paramref name="root"/>.</summary>
    private bool TryFootprint(Transform root, out DeskRect footprint)
    {
        footprint = default;
        bool any = false;
        Bounds all = default;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(false))
        {
            if (!r.enabled)
                continue;
            if (!any)
                all = r.bounds;
            else
                all.Encapsulate(r.bounds);
            any = true;
        }
        if (!any)
            return false;
        Vector3 min = all.min, max = all.max;
        float y = surface.transform.position.y;
        footprint = InViewFrame(new[] { new Vector3(min.x, y, min.z), new Vector3(max.x, y, min.z), new Vector3(min.x, y, max.z), new Vector3(max.x, y, max.z) });
        return true;
    }

    /// <summary>The four corners of <paramref name="box"/>'s footprint at height <paramref name="y"/>.</summary>
    private static Vector3[] Corners(MachineBox box, float y)
    {
        Vector3 c = new Vector3(box.CentreX, y, box.CentreZ), a = new Vector3(box.AxisX, 0f, box.AxisZ) * box.HalfWidth, b = new Vector3(-box.AxisZ, 0f, box.AxisX) * box.HalfDepth;
        return new[] { c - a - b, c + a - b, c - a + b, c + a + b };
    }

    /// <summary>The rectangle enclosing <paramref name="corners"/> in the rest's frame on the desk (RestRight, RestForward: x right, y away from the chair, metres from the desk's centre).</summary>
    private DeskRect InViewFrame(IEnumerable<Vector3> corners)
    {
        Vector3 origin = surface.transform.position, right = RestRight, forward = RestForward;
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach (Vector3 c in corners)
        {
            float x = Vector3.Dot(c - origin, right), y = Vector3.Dot(c - origin, forward);
            minX = Mathf.Min(minX, x);
            maxX = Mathf.Max(maxX, x);
            minY = Mathf.Min(minY, y);
            maxY = Mathf.Max(maxY, y);
        }
        return new DeskRect((minX + maxX) / 2f, (minY + maxY) / 2f, maxX - minX, maxY - minY);
    }

    /// <summary>
    /// A paper let go goes to <paramref name="rest"/> (DropResolver), judged
    /// with its root at <paramref name="at"/>, where it lies once its size
    /// ends its ease (DeskDocument.SettledRoot). Resting there, it stays: its
    /// root moves with the rest of the ease, so the held point stays where the
    /// pointer let it go (DeskDocument.GrowRoundHeldPoint; FOLD-01 round 4,
    /// G4). Else it goes there (MoveTo).
    /// </summary>
    private void LayDown(DeskDocument paper, Vector3 rest, Vector3 at)
    {
        if ((rest - at).sqrMagnitude > 1e-8f)
        {
            MoveTo(paper, rest);
            return;
        }
        paper.GrowRoundHeldPoint();
        ApplyLive(paper);
    }

    /// <summary>A dropped paper goes to <paramref name="rest"/> (DropResolver): nowhere when it already lies there (it rests exactly where it was released); else the short way, over any casing.</summary>
    private void MoveTo(DeskDocument paper, Vector3 rest)
    {
        if ((rest - paper.transform.position).sqrMagnitude > 1e-8f)
            Slide(paper, rest, paper.transform.rotation);
        else
            ApplyLive(paper);
    }

    /// <summary>
    /// Slides a paper, turning it to lie at <paramref name="facing"/> on the
    /// way (eased with the slide); it is inert while sliding and its liveness
    /// is re-applied when it lands. A paper its drag let go goes straight
    /// along the desk, drawn above every prop as it was held (HeldOnTop
    /// through the drag's camera, its picture unchanged: DeskDocument.CarryOnTop;
    /// FOLD-01 round 2, F4: a release over a casing moves along the desk, it
    /// does not hop over the casing toward the camera). Else (no camera yet)
    /// from where it shows over every machine's casing it comes over
    /// (DockPath.Over: never through one).
    /// </summary>
    private void Slide(DeskDocument paper, Vector3 target, Quaternion facing)
    {
        Vector3 from = paper.CarriedFrom;
        Camera eye = paper.Drag != null ? paper.Drag.DragCamera : null;
        if (eye != null)
        {
            float seconds = DeskCarry.Seconds(Vector3.Distance(from, target), config.dockSpeed, config.paperSlideSeconds);
            paper.CarryOnTop(new List<Vector3> { target }, facing, seconds, eye, HeldRatio(eye, target.y), () => ApplyLive(paper));
        }
        else
        {
            List<Vector3> way = Way(from, target, Grow(paper));
            paper.Carry(way, facing, WaySeconds(from, way), () => ApplyLive(paper));
        }
        ApplyLive(paper);
    }

    /// <summary>A paper on the desk takes input while the papers are allowed, DeskPapers lets it be dragged, it is not sliding and it is in no machine, and is in the raycast while the papers are allowed.</summary>
    private void ApplyLive(DeskDocument paper)
    {
        bool live = !paper.IsSliding && (paper == _slip ? _slipLive : _live && _state != null && _state.CanDrag(paper.Index) && !_docks.IsDocked(paper.Index));
        paper.SetLive(live, live, paper == _slip ? _slipLive : _live);
    }

    /// <summary>
    /// Stack heights (PaperLayers.Lifts): each paper and the rulebook lifted
    /// by its place in the stack and the thickness of all under it, the
    /// lowest clear of the desk top (Saleh's 1007d playtest: papers clipped
    /// into the table), the top one DeskConfigSO.topLift higher (BUG-40b: the
    /// order reads at a glance); the dragged paper or rulebook lifted above
    /// the whole stack (the pick-up pop); a docked paper its own thickness over
    /// its dock. A reorder shows in the same frame (every resting paper's lift
    /// is set at once); only <paramref name="settling"/> (a paper just let go)
    /// and the dragged paper ease on their springs. Each paper whose rank
    /// changed raises DeskEvents.StackChanged (DOC-LOOK's contact shadow).
    /// </summary>
    private void ApplyStack(int settling = int.MinValue)
    {
        // One stacking rule (PaperLayers): each one's bottom lies over every part of the one under it, so the paper on top hides all of each paper under it.
        _stackThickness.Clear();
        _stackRise.Clear();
        for (int i = 0; i < _stack.Count; i++)
        {
            _stackThickness.Add(Thickness(_stack[i]));
            _stackRise.Add(_stack[i] >= 0 && _stack[i] < _papers.Count && _papers[_stack[i]] != null ? _papers[_stack[i]].Rise : 0f);
        }
        float[] lifts = PaperLayers.Lifts(_stackThickness, config.paperStackStep, _stackRise);
        if (lifts.Length > 0)
            lifts[lifts.Length - 1] += config.topLift;
        float top = lifts.Length > 0 ? lifts[lifts.Length - 1] + PaperLayers.PartsDepth : PaperLayers.StackStep(config.paperStackStep);
        foreach (DeskDocument paper in _papers)
        {
            if (paper == null)
                continue;
            int index = paper.Index;
            if (paper.IsDocked)
                paper.SetLift(paper.Thickness + DockGap);
            else if (index == _dragged)
                paper.SetLift(top + paper.Thickness + config.dragLift);
            else
                paper.SetLift(LiftOf(index, lifts), index != settling);
            int rank = _stack.IndexOf(index);
            if (!_ranks.TryGetValue(index, out int was) || was != rank)
            {
                _ranks[index] = rank;
                DeskEvents.RaiseStackChanged(paper, rank);
            }
        }
        ApplySlipLift(lifts, top, settling);
        if (rulebook != null)
        {
            // Its drag's lift goes on at the pick-up and off at the drop eased (DeskLiftEase: FOLD-01 round 2, F2), a reorder at once.
            bool picked = _rulebookDragged != _rulebookLiftDragged;
            _rulebookLiftDragged = _rulebookDragged;
            rulebook.SetLift(_rulebookDragged ? top + rulebook.Thickness + config.dragLift : LiftOf(RulebookId, lifts), picked);
        }
    }

    /// <summary>The thicknesses of the stack and what stands over each one's face (a shut passport's front half), bottom first (reused).</summary>
    private readonly List<float> _stackThickness = new List<float>(), _stackRise = new List<float>();

    /// <summary>The thickness of stack id <paramref name="id"/>: the rulebook's, or a paper's.</summary>
    private float Thickness(int id)
    {
        if (id == RulebookId)
            return rulebook != null ? rulebook.Thickness : 0f;
        if (id == SlipId)
            return _slip != null ? _slip.Thickness : config.paperThickness;
        return id >= 0 && id < _papers.Count && _papers[id] != null ? _papers[id].Thickness : config.paperThickness;
    }

    /// <summary>Stack id <paramref name="id"/>'s lift from <paramref name="lifts"/> (a paper not in the stack lies at the first place).</summary>
    private float LiftOf(int id, float[] lifts)
    {
        int at = _stack.IndexOf(id);
        return at >= 0 && at < lifts.Length ? lifts[at] : PaperLayers.Lifts(new[] { Thickness(id) }, config.paperStackStep)[0];
    }

    /// <summary>
    /// True when the camera <paramref name="camera"/> sees paper
    /// <paramref name="document"/>'s face at <paramref name="world"/>: no other
    /// paper or the rulebook lies over it there (the first of them a
    /// ray from the camera meets is that paper; nothing of them met counts as
    /// shown). The guide's arrow points only at what shows (GuideDirector).
    /// </summary>
    public bool Shows(int document, Vector3 world, Camera camera)
    {
        if (camera == null)
            return true;
        Vector3 from = camera.transform.position;
        Vector3 way = world - from;
        float distance = way.magnitude;
        if (distance <= 0f)
            return true;
        // The nearest paper or rulebook on the line of sight decides; no allocation (the guide's arrow asks every frame).
        int count = Physics.RaycastNonAlloc(from, way / distance, ShowsHits, distance + 0.05f, 1 << OfficeLayers.InteractableLayer, QueryTriggerInteraction.Collide);
        float nearest = float.MaxValue;
        DeskDocument top = null;
        bool book = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = ShowsHits[i];
            if (hit.distance >= nearest)
                continue;
            DeskDocument paper = hit.collider.GetComponentInParent<DeskDocument>();
            if (paper != null)
            {
                nearest = hit.distance;
                top = paper;
                book = false;
            }
            else if (hit.collider.GetComponentInParent<DeskRulebook>() != null)
            {
                nearest = hit.distance;
                top = null;
                book = true;
            }
        }
        if (book)
            return false;
        if (top != null)
            return top.Index == document && _papers.Contains(top);
        return true;
    }

    /// <summary>Shows' reused hit buffer (more colliders than the desk ever stacks on one line of sight).</summary>
    private static readonly RaycastHit[] ShowsHits = new RaycastHit[64];

    /// <summary>A paper slides onto the bed and its scan starts: it is the scanner's (MachineOccupancy) at its docked size, the lid held open until it lies there (cut short: the lid lets go), the relay click (scanner_start), the glowing bar crossing the glass as the scan runs (DeskScanner.Sweep); the done beep is DeskScanner.Pulse's.</summary>
    private void StartScan(DeskDocument paper)
    {
        // over the casing and down onto the glass, square to the bed, the lid held open until it lies there (the scan waits: Update)
        if (!_docks.Dock(paper.Index, DeskMachine.Scanner))
            Debug.LogError($"[Desk] paper {paper.Index} went onto the scanner's bed while the bed was not free (MachineOccupancy): BUG-24's one paper per machine is broken.");
        paper.SetDocked(true, paper.DockScale);
        ApplyStack();
        scanner.HoldOpen(true);
        Vector3 from = paper.CarriedFrom;
        List<Vector3> way = Points(DockPath.OnTo(Tuple(from), Tuple(scanner.DockPoint(MachineDock.Bed)), Casings(), Grow(paper), config.dockClearance));
        paper.Carry(way, scanner.DockFacing(MachineDock.Bed), WaySeconds(from, way), () =>
        {
            scanner.HoldOpen(false);
            ApplyLive(paper);
        }, () => scanner.HoldOpen(false));
        ApplyLive(paper);
        Sounds.Play(SoundCues.ScannerStart);
    }

    /// <summary>True when <paramref name="point"/> lies on the scanner's bed and the scanner is on the desk today (ScannerDay.Hidden: not before it is introduced).</summary>
    private bool OnScanner(Vector3 point) => !_scanners.Hidden && scanner.Contains(point);

    /// <summary>The day-1 scan note (DeskHints): re-evaluated at every hand-over, read, drop, finished scan and case end; it goes after the day's first read or scan.</summary>
    private void RefreshHint()
    {
        if (scanHint == null)
            return;

        bool paperOnDesk = _state != null && _state.OnDeskCount > 0;
        scanHint.gameObject.SetActive(config != null && !_scanners.Hidden &&
                                      DeskHints.ScanHintVisible(config.scanHintKey, _day, config.scanHintUntilDay, _scansToday + _readsToday, paperOnDesk));
    }
}
