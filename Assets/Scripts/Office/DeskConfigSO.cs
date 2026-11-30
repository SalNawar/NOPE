using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Tuning for the physical desk in the office (pieces 7 and the office move):
/// screen power, the desktop's clone on the PC, the scanner, the papers on the
/// desk, the traveller, the traveller wheel and its speech bubble's pacing
/// (piece 8), the day-1 desk notes, the counter and the desk (Papers,
/// Please's zones: a document small on the counter, full size on the desk; a
/// paper's printed form is FormStyleSO's), the stamp bar and the desk view. Geometry that belongs to the art
/// (where the desk, the PC, the scanner and the traveller are) comes from the
/// art scene's anchors (OfficeSceneContractSO), so another office supplies its
/// own. Created and assigned by Tools > TimeDesk > Build Office UI
/// (Assets/Data/Config/Desk_Default.asset). Every knob is read at runtime; the
/// checks on them (the counter's spots, the wheel's fit, the paper's size
/// against the form style's aspect) run only in the builder: re-run it after
/// changing the counter's spots, a wheel size or the paper.
/// </summary>
[CreateAssetMenu(fileName = "Desk_Default", menuName = "TimeDesk/Office/Desk Config")]
public sealed class DeskConfigSO : ScriptableObject
{
    [Header("Screen power")]
    /// <summary>True when the screen is on at the start of a shift.</summary>
    public bool screenStartsOn = true;

    /// <summary>Which events turn a dark screen on.</summary>
    public PcWakeRules wake = new PcWakeRules();

    /// <summary>The frame's power LED colour while the screen is on.</summary>
    public Color ledOnColor = new Color(0.35f, 0.95f, 0.45f, 1f);

    /// <summary>The frame's power LED colour while the screen is off.</summary>
    public Color ledOffColor = new Color(0.15f, 0.17f, 0.15f, 1f);

    [Header("The desktop's clone on the PC")]
    /// <summary>Pixel size of the render texture the office PC's screen shows (the 4:3 desktop).</summary>
    public Vector2Int cloneResolution = new Vector2Int(1024, 768);

    /// <summary>Brightness of the clone on the glass (1 = as rendered; a CRT glows a little under the room's light).</summary>
    [Range(0.2f, 2f)] public float cloneBrightness = 1f;

    /// <summary>How much of the glass the fitted desktop fills (below 1 keeps the picture off a curved glass's rounded edges).</summary>
    [Range(0.5f, 1f)] public float cloneFill = 0.92f;

    [Header("The PC's model")]
    /// <summary>The desk PC's model on the painted desk (PcRetro.fbx, built by tools/art/blender/pc_retro.py; PaintedPcModel.Wear): empty keeps the painted CRT and keyboard.</summary>
    public GameObject pcModel;

    [Header("Scanner")]
    /// <summary>Seconds a desk scan takes per paper (the shift clock keeps running): a fast sweep (drop and go, the scanner app spec §1: about 0.8 s).</summary>
    [Min(0.1f)] public float scanSeconds = 0.8f;

    /// <summary>Seconds a scan by hand takes with the Analysis Scanner (its pass: faster sweeps that also mark the first fault, the scanner app spec §1); a scan the Auto-Feed Scanner feeds itself keeps scanSeconds.</summary>
    [Min(0.1f)] public float analysisScanSeconds = 0.5f;

    /// <summary>The tint the Analysis beacon's click leaves on the two boxes of the pair the analysis marked (the desk machines spec §10; a translucent amber, under a logged difference's mark).</summary>
    public Color analysisFlagTint = new Color(1f, 0.7f, 0.24f, 0.4f);

    /// <summary>The deepest shadow behind the scanner, in metres, where its body hides a paper from the office camera (ScannerClearance.Shadow; registered in DeskObstacles, so a paper dropped there rests just clear of it: the desk-first redesign, item 4).</summary>
    [Min(0f)] public float scannerShadowMax = 0.35f;

    /// <summary>The day-1 note above the scanner: a UI string key (world_source.json ui.strings; empty = no note).</summary>
    public string scanHintKey = "desk.scanHint";

    /// <summary>The last day the scanner note shows (0 = never).</summary>
    [Min(0)] public int scanHintUntilDay = 1;

    [Header("Papers")]
    /// <summary>A paper's size on the desk in metres (width, depth): larger than life, so its title reads from the chair.</summary>
    public Vector2 paperSize = new Vector2(0.26f, 0.34f);

    /// <summary>How many spots papers handed over land on along the counter (DeskZones.CounterSpot; reused in turn when a traveller has more papers). Read at runtime; Build Office UI checks that every paper a traveller carries has a spot.</summary>
    [Min(1)] public int counterSpots = 4;

    /// <summary>The distance between two of the counter's spots, in metres (closer when the counter is too short).</summary>
    [Min(0f)] public float counterSpacing = 0.17f;

    /// <summary>Seconds a paper takes to slide by itself (back from the scanner, away at the decision: the hand-back's slide away); the least time of any way across the desk.</summary>
    [Min(0f)] public float paperSlideSeconds = 0.25f;

    /// <summary>Seconds the papers take to make room when the rulebook folder comes out or opens (D68): long enough that a 0.4 m slide moves a paper 40 px or less between frames at 1920x1080.</summary>
    [Min(0f)] public float makeRoomSeconds = 0.9f;

    /// <summary>How far inside the mat rectangle the papers that make room keep (metres): the painted leather's stitch line lies inside the rectangle, so a paper pushed aside never lies over the stitch (FolderRoom's mat).</summary>
    [Min(0f)] public float matStitchInset = 0.025f;

    /// <summary>How fast a shut folder's hold on the mat eases in while the folder is dragged out of its pocket (metres a second; 0.48 is 6 px a frame at 60 fps and 1080p), so the ease does not change with the frame rate.</summary>
    [Min(0f)] public float folderEaseSpeed = 0.48f;

    /// <summary>
    /// The staged hand-over (DOC-HANDLE, BUG-49b; the feel bible's A10): each
    /// paper the traveller hands over slides in from the hand-over point onto
    /// the counter in handOverSeconds (0.35 to 0.5) and lands with a slap
    /// (its landing settle, and DeskEvents.DocumentLanded on that frame: the
    /// sound is FEEDBACK's), each next paper handOverStagger seconds after the
    /// one before (one paper bound per frame at most: call-next never builds
    /// every paper in one frame, BUG-65g); paperPool clones of the paper
    /// template wait ready, made one per frame between cases.
    /// </summary>
    [Range(0.35f, 0.5f)] public float handOverSeconds = 0.42f;

    /// <inheritdoc cref="handOverSeconds"/>
    [Min(0f)] public float handOverStagger = 0.08f;

    /// <summary>The turn in degrees a handed-over paper starts with: it twists back to lie square as it slides in (documents-12, Saleh 2026-10-07: "slided and twist then become a document on the desk"); the sign alternates paper by paper.</summary>
    [Range(0f, 45f)] public float handOverTwist = 14f;

    /// <inheritdoc cref="handOverSeconds"/>
    [Min(0)] public int paperPool = 6;

    /// <summary>Height between two stacked papers in metres (each paper above the desk adds one step).</summary>
    [Min(0.0002f)] public float paperStackStep = 0.0015f;

    /// <summary>How high a dragged paper is lifted above the stack, in metres (the pick-up pop).</summary>
    [FormerlySerializedAs("heldPaperLift"), Min(0f)] public float dragLift = 0.02f;

    /// <summary>How much higher the top paper of the stack lies than the stack's own step (metres; DOC-HANDLE, BUG-40b): its edge stands off the one under it, so the order reads at a glance (the contact shadow by rank is DOC-LOOK's).</summary>
    [Min(0f)] public float topLift = 0.003f;

    /// <summary>
    /// A held thing drawn above everything (DOC-HANDLE, BUG-8; HeldOnTop): it
    /// is drawn in front of every prop up to the tallest registered obstacle
    /// (DeskObstacles), and never lower than heldClearance metres over the
    /// desk (props not registered yet), moved toward the camera along its rays
    /// (its picture unchanged) at most down to heldLeastRatio of the way.
    /// </summary>
    [Min(0f)] public float heldClearance = 0.16f;

    /// <inheritdoc cref="heldClearance"/>
    [Range(0.1f, 1f)] public float heldLeastRatio = 0.3f;

    /// <summary>The part of the reading view's screen a resting paper lies wholly inside (viewport; DOC-HANDLE, BUG-6: the whole paper stays in view, DropResolver): a dropped paper that would reach past it rests just inside it.</summary>
    public Rect restViewport = new Rect(0.01f, 0.02f, 0.98f, 0.96f);

    /// <summary>
    /// Papers and the machines (Saleh's 1018a playtest: "when you move a
    /// document to a machine it should move to the correct elevation and
    /// orintation"; IPaperDock, DockPath): how far over a machine's casing a
    /// paper passes (metres: dragged over it, and on every way over it), how
    /// fast it is carried into a machine's dock, out and back (metres a second;
    /// never quicker than paperSlideSeconds), how much of a card's length goes
    /// into a slot (the rest stays out of the mouth, to be taken back), and how
    /// far a passport may overhang the chip reader's pad (a share: DockFit
    /// sizes it to the pad).
    /// </summary>
    [Min(0f)] public float dockClearance = 0.02f;

    /// <inheritdoc cref="dockClearance"/>
    [Min(0.05f)] public float dockSpeed = 0.9f;

    /// <inheritdoc cref="dockClearance"/>
    [Range(0.1f, 1f)] public float slotInsertShare = 0.6f;

    /// <inheritdoc cref="dockClearance"/>
    [Range(0f, 0.5f)] public float padOverhang = 0.08f;

    /// <summary>A refused paper's or the folder's shake in place (the feel bible's A11: a machine's "no", the counter before the verdict): side to side this far (metres), this many cycles in this many seconds (PaperPhysics.Shake); it never flies back.</summary>
    [Min(0f)] public float refuseShakeDistance = 0.004f;

    /// <inheritdoc cref="refuseShakeDistance"/>
    [Min(0f)] public float refuseShakeSeconds = 0.2f;

    /// <inheritdoc cref="refuseShakeDistance"/>
    [Min(1)] public int refuseShakeCycles = 3;

    [Header("The counter and the desk (Papers, Please's zones, Saleh 2026-10-06)")]
    /// <summary>The counter: the slim strip this deep (metres) at the desk's far edge along the office view, on the traveller's side (Saleh 2026-10-06: "reduce the size of the top counter line"; it was 0.14; 0.09 from the counter-strip-9cm run, 2026-11-27, where a paper let go 7 cm in was refused at 5 cm; 0.06 since inspect-controls-rests, 2026-11-29, audit desk-interaction-30: Saleh asked for a smaller line again); a paper dropped there once the passport carries its verdict hands the papers back, before that it bounces back to the desk.</summary>
    [FormerlySerializedAs("handBackDepth"), Min(0.02f)] public float counterDepth = 0.06f;

    /// <summary>How far nearer than the counter's far edge the papers handed over land (metres: their centres' row, DeskZones.CounterSpot); small papers there reach over the slim strip onto the desk. 0.07 x 1.8 (D66: the papers grew 1.8 times; at 0.07 a passport or a form, 19 cm deep on the counter, passed the far edge under the counter's lip).</summary>
    [Min(0f)] public float counterSpotInset = 0.126f;

    /// <summary>A document's scale on the counter (small: a share of its real size on the desk, readClose; PaperSizes.SheetScale: one world size per zone, whatever the view).</summary>
    [Range(0.2f, 1f)] public float counterScale = 0.6f;

    /// <summary>The least size (screen px, both ways) of the press box of a paper on the counter: the paper shows tiny there, its box grows, not the paper (GrabPad).</summary>
    [Min(0f)] public float counterGrabPx = 52f;

    /// <summary>How far (screen px) that press box reaches past the paper's edge on each side (GrabPad).</summary>
    [Min(0f)] public float counterGrabMarginPx = 24f;

    /// <summary>How much nearer each next row of the counter's spots lies once a traveller's papers outnumber them (metres; the row also shifts half a spot across: a staggered fan, each paper's header in view; DeskZones.CounterSpot).</summary>
    [Min(0f)] public float counterRowDepth = 0.05f;

    /// <summary>The papers' real sizes on the desk (millimetres, one common scale: its one size on the desk, in the office view and the reading view alike, Saleh's D1) and the read-close lift in inspect mode (its type bars, its time, its bottom band): doc-read-close, Saleh 2026-11-11, "A: lift to read".</summary>
    public PaperRealSizes readClose = new PaperRealSizes();

    /// <summary>How thick each thing lying on the desk is (metres; Saleh's 1007d playtest: "too flat when you see them from the side"; D82, 2026-11-28: "my dude just make real 3d objects"): a sheet of paper (a ticket, a permit, a form: 2 mm), a plastic card (3 mm), the shut passport (12 mm: each of its two halves, a board and its pages, is half of it); D82's floors are 1.2, 2 and 7 mm, and the office view shows about 0.9 px per mm at the mat at 1920x1080, so an edge of these reads 2 to 5 px, the rulebook's folder (its boards and loose sheets), each one solid (PaperSolid). The stack makes room for it (PaperLayers.Lifts) and the contact shadow lies at its foot.</summary>
    [Min(0.0001f)] public float paperThickness = 0.002f, cardThickness = 0.003f, bookletThickness = 0.012f, folderThickness = 0.0055f;

    /// <summary>A held sheet's sag (documents-20, Saleh: "make documents behave like paper, not like cardboard"; D63: "a bend under the hand"): its far end droops this far from the grip at a full hold (metres; a card and the passport stay stiff), easing in over heldSagSeconds once picked up and flat again over sagSettleSeconds once let go (under the brief's 0.4 s).</summary>
    [Min(0f)] public float heldSag = 0.02f, heldSagSeconds = 0.15f, sagSettleSeconds = 0.25f;

    /// <summary>A held sheet's curl across where the hand pinches it (paper-flex-3, documents-20): its side edges rise this far toward the viewer at the grip, fading to none at its ends (metres, PaperBend.Sag), eased with the sag. The office camera looks along the droop, so the curl is what makes the arch read there.</summary>
    [Min(0f)] public float heldCurl = 0.015f;

    /// <summary>A passport's turning pages (paper-flex-2, documents-20): the free edge of its front half trails the swing this far from flat at a full swing's bow (metres, BookletFlip.Flex), flat again at rest; the shut passport stays stiff.</summary>
    [Min(0f)] public float pageTurnBow = 0.012f;

    /// <summary>The passport's outer corners' radius (metres; its pages' corners at the gutter stay square).</summary>
    [Min(0f)] public float bookletCorner = 0.003f;

    /// <summary>The long side of a paper's face texture (texels: its print baked onto its solid, DeskDocument.Face; read close in a lift, so about twice the lifted paper's long side on the screen).</summary>
    [Min(16)] public int faceTexels = 2048;

    /// <summary>The contact shadow of a thing lying on the desk (DeskPaperDepth): how far it reaches outside the outline and how far it falls toward the bottom right (metres), and its darkness (0 to 1).</summary>
    [Min(0f)] public float shadowSpread = 0.005f, shadowOffset = 0.007f;

    /// <inheritdoc cref="shadowSpread"/>
    [Range(0f, 1f)] public float shadowAlpha = 0.55f;

    /// <summary>The contact shadow while the thing is held up by a drag: wider, further and softer (DeskPaperDepth eases to it in shadowLiftSeconds and back in shadowDropSeconds).</summary>
    [Min(0f)] public float shadowHeldSpread = 0.022f, shadowHeldOffset = 0.026f;

    /// <inheritdoc cref="shadowHeldSpread"/>
    [Range(0f, 1f)] public float shadowHeldAlpha = 0.4f;

    /// <inheritdoc cref="shadowHeldSpread"/>
    [Min(0f)] public float shadowLiftSeconds = 0.12f, shadowDropSeconds = 0.08f;

    /// <summary>How far a paper lies turned from square on the desk, at most (degrees; each paper its own share of it, fixed for the paper: it lies as if dropped by hand).</summary>
    [Range(0f, 10f)] public float paperJitter = 1.4f;

    /// <summary>The photo's tint while its paper lies on the desk, full size (evenly lit, unlike travellerTint on the counter).</summary>
    [FormerlySerializedAs("examineTint")] public Color readingTint = Color.white;

    [Header("Traveller")]
    /// <summary>The traveller figure's height in metres (feet at the traveller anchor).</summary>
    [Min(0.5f)] public float travellerHeight = 1.8f;

    /// <summary>Tint on the traveller's layers and photo (the art is unlit; this sits it into the room's light).</summary>
    public Color travellerTint = new Color(0.9f, 0.88f, 0.84f, 1f);

    [Header("Hall queue (the travellers waiting behind the one at the desk)")]
    /// <summary>The most queue figures the hall draws (one per waiting traveller).</summary>
    [Min(0)] public int hallQueueLimit = 6;

    /// <summary>Where the first figure stands from the traveller's feet: metres to the right, metres back.</summary>
    public Vector2 hallQueueFirst = new Vector2(1.1f, 1.2f);

    /// <summary>The step from one figure to the next in line: metres to the right, metres back.</summary>
    public Vector2 hallQueueStep = new Vector2(0.45f, 1f);

    /// <summary>Tint on the queue figures: dim, so they read as the hall's background.</summary>
    public Color hallQueueTint = new Color(0.3f, 0.32f, 0.38f, 1f);

    /// <summary>How fast a figure steps forward, metres per second.</summary>
    [Min(0.1f)] public float hallQueueSpeed = 1.2f;

    [Header("Traveller wheel (overlay reference px; Build Office UI checks the fit)")]
    /// <summary>The ring's horizontal and vertical radii (read at runtime; Build Office UI checks that the content's menu fits): 365 x 225 fits nine choices, the hub's worst case with the differences entry (wave 5, lesson 3).</summary>
    public Vector2 wheelRadii = new Vector2(365f, 225f);

    /// <summary>Every ring item's size (read at runtime; Build Office UI checks that the content's menu fits).</summary>
    public Vector2 wheelItemSize = new Vector2(240f, 44f);

    /// <summary>The centre slot's size ("&lt; Back"; read at runtime; Build Office UI checks that the content's menu fits).</summary>
    public Vector2 wheelCentreSize = new Vector2(150f, 44f);

    /// <summary>Where the centre slot (the round BACK) sits from the ring's centre: in the ring's top-left corner, clear of the traveller's face and chest and of every pill (the ellipse never reaches the corner).</summary>
    public Vector2 wheelCentreOffset = new Vector2(-380f, 260f);

    /// <summary>The least gap between two ring items, or an item and the centre (the builder's fit check).</summary>
    [Min(0f)] public float wheelItemGap = 8f;

    /// <summary>The day-1 note above the traveller: a UI string key (world_source.json ui.strings; empty = no note).</summary>
    public string wheelHintKey = "desk.wheelHint";

    /// <summary>The last day the wheel note shows (0 = never).</summary>
    [Min(0)] public int wheelHintUntilDay = 1;

    /// <summary>The wheel note's height above the traveller's feet in metres. It is fixed and does not follow travellerHeight: above the 2.45 m traveller's head in the office view, and whole in the 5:4 reading view.</summary>
    [Min(0f)] public float wheelHintHeight = 2.64f;

    /// <summary>The wheel note's distance from the chair along its line of sight, as a share of the hand-over's distance: on the desk's side of the bars. The note shrinks by the same share, so its place and size in the office view do not change; a smaller share brings it lower in the reading view.</summary>
    [Range(0.1f, 1f)] public float wheelHintNearShare = 0.77f;

    [Header("Speech bubble (the traveller's lines, one after another)")]
    /// <summary>Seconds the traveller's last line stays up once fully shown, when no other line follows.</summary>
    [Min(0.1f)] public float bubbleSeconds = 4f;

    /// <summary>Characters a line types out per second (0 = the whole line at once).</summary>
    [Min(0f)] public float bubbleCharsPerSecond = 40f;

    /// <summary>The least seconds a line stays up once fully shown before the next line replaces it (never more than bubbleSeconds).</summary>
    [Min(0f)] public float bubbleMinSeconds = 1.5f;

    /// <summary>Seconds the traveller stays after their reaction's last line is fully shown, then leaves (the personalities spec's R4; 0 leaves at once, the reaction only in the transcript); calling the next traveller ends it at once. Authored here: Generate World never writes it.</summary>
    [Min(0f)] public float reactionSeconds = 2.5f;

    [Header("The city view (the desk-first redesign, item 6; Saleh 2026-10-07)")]
    /// <summary>Seconds of the hall's turn toward its window wall (the art's left pan) when the player looks at the city; the turn back takes as long (a cut under Reduced Motion).</summary>
    [Min(0f)] public float citySeconds = 0.6f;

    /// <summary>The share of the turn (0..1) after which the whole city panorama starts fading in (on the way back it fades out first, then the hall turns back).</summary>
    [Range(0f, 1f)] public float cityFadeFrom = 0.5f;

    /// <summary>Seconds of the city panorama's fade in and out (0: a cut at the fade's start).</summary>
    [Min(0f)] public float cityFadeSeconds = 0.7f;

    /// <summary>Seconds the desk's own controls (the PC and STAMPS pull tabs, the red inspect button) take to fade out as the view turns to the city, and back in as it returns (the orchestrator, run 7's integration: in the city view only the DESK tab shows); the office's callouts over the hall (the speech bubble, the board's tooltip: OfficeCallouts) fade as fast as the reading view or the city takes over and back as the office returns; a cut under Reduced Motion.</summary>
    [Min(0f)] public float cityDeskControlsFadeSeconds = 0.15f;

    /// <summary>The clearance (overlay reference px) the office's edge pull tabs keep round the calendar on the corkboard (EdgeTabClearance; Saleh 2026-10-18: "the pc ui label is over the calander").</summary>
    [Min(0f)] public float edgeTabCalendarClearance = 10f;

    /// <summary>The desk CRT's clock plate (CrtClock; Saleh 2026-10-18: "the pc should have time and date too"): its width and height as shares of the desktop as the glass shows it, in the desktop's bottom-right corner over the taskbar's tray; large enough that the time and the date read at 1280x720.</summary>
    public Vector2 crtClockSize = new Vector2(0.5f, 0.3f);

    /// <summary>The colour round the city panorama where it does not fill the screen (it is shown whole, fitted inside the screen; the palette's ink).</summary>
    public Color cityMatte = new Color(0.169f, 0.11f, 0.141f, 1f);

    /// <summary>The city's depth parallax as it comes into view (Saleh 2026-10-07: "why is the city not animated and no parallax when you switch to it"): its pan (the whole painting slides, in shares of the painting; the flying traffic in front slides further; never the shader's depth-map reprojection, which doubled the painted edges full screen, Saleh 2026-10-08) at the reveal, settling to 0 over citySettleSeconds; the panorama is cropped by as much at each side so the sweep never runs off the painting.</summary>
    [Range(0f, 0.2f)] public float cityParallax = 0.05f;

    /// <summary>Seconds the city's parallax sweep takes to settle once the city shows.</summary>
    [Min(0f)] public float citySettleSeconds = 1.8f;

    /// <summary>While the city shows, the pointer looks around it: its pan follows the pointer's place across the screen by this much at the edges (shares of the painting; 0: off), smoothed.</summary>
    [Range(0f, 0.2f)] public float cityLookParallax = 0.02f;

    /// <summary>The pace of the city's moving sky, airship, bus and headlights in the city view, against the hall window's (the shader's _AtmospherePace; 1: as slow as the hall window draws them, which reads as still full screen).</summary>
    [Min(0f)] public float cityAtmospherePace = 8f;

    /// <summary>The headlights' size in the city view, against the hall window's (the shader's _HeadlightSize).</summary>
    [Min(0.1f)] public float cityHeadlightSize = 6f;

    /// <summary>The flying traffic in the city view (the hall window's lanes, HallCityExterior.lanes, drawn over the panorama, each pass from off one edge of the frame to off the other): its speed against the hall window's.</summary>
    [Min(0f)] public float cityTrafficPace = 2.5f;

    /// <summary>The flying traffic's size in the city view, against its size in the hall window.</summary>
    [Min(0.1f)] public float cityTrafficScale = 1.8f;

    [Header("Inspection at the desk (the desk-first redesign, item 11)")]
    /// <summary>Where the rulebook folder lies: metres right of and ahead of the mat's centre along the office view's level right and forward (inside the desk view's frame; negative right: left of the mat); its open folder fills the reading view's left, its page (the right sheet) left of where the papers land (DeskController's reading spots).</summary>
    public Vector2 rulebookAt = new Vector2(-0.25f, -0.06f);

    [Header("Stamps (Papers, Please's stamp bar, Saleh 2026-10-06: the art's 3D stamps)")]
    /// <summary>How high above the desk the stamps' dies hang while the bar is out (metres): a paper slides under them (above a dragged paper's lift), and a press dips them down onto it.</summary>
    [Min(0.005f)] public float stampHover = 0.03f;

    /// <summary>The stamp rack's size against the model's (the brass drawer standing open as a fixed rack, its mechanism and its daters; the desk layout spec §2; where it stands is DeskLayoutSettings.stampRack).</summary>
    [Range(0.3f, 1f)] public float stampDrawerScale = 0.58f;

    /// <summary>The least distance the stamp drawer rests toward the chair from its place while it is closed (metres; the tray goes further when the camera would still see it there, so it is never seen to appear or vanish); it slides in from there when the desk view is on and back when it ends (sound-02, desk-interaction-23).</summary>
    [Range(0.05f, 3f)] public float stampDrawerReach = 2f;

    /// <summary>How wide the painted glasses lie across their stand, as a share of the stand's width (0.85 = a little narrower than the stand, so the temples seen in perspective stay inside the tray walls, and still a little wider than the pair the bake painted on the stand, which the meshes cover; the bake laid them 0.24 m wide over a 0.2 m stand span: desk-interaction-55, "Put the glasses in the right place").</summary>
    [Range(0.3f, 1.2f)] public float glassesFit = 0.85f;

    /// <summary>The stamp drawer's slide (a heavy drawer: it does not overshoot; stiff enough that it has stopped creeping 0.6 s after the camera stops, wave-f-rests: 120 left a 537 px frame diff there, 200 did not close it).</summary>
    public SpringTuning stampDrawerSlide = SpringTuning.WithRatio(500f, 1.05f, 2f);

    /// <summary>The daters' ink (the desk machine spec §1; DaterInk): how much lighter each print since inking is.</summary>
    [Range(0f, 0.2f)] public float daterInkFade = 0.035f;

    /// <summary>The least density a dater's pad ever prints (it never runs out: a look, not a resource).</summary>
    [Range(0f, 1f)] public float daterInkFloor = 0.45f;

    /// <summary>How much one print's density may vary around the pad's.</summary>
    [Range(0f, 0.3f)] public float daterInkSpread = 0.08f;

    [Header("Desk machines (the desk machines spec §1; their places: DeskLayoutSettings)")]
    /// <summary>The UV torch's size against its model's life size (smaller than the other machines': it is held over the papers, close to the reading view).</summary>
    [Min(0.1f)] public float uvTorchScale = 1f;

    /// <summary>The chip reader's cycle (ChipReaderCycle): seconds a paper takes to go in, to be read, to show its result before it comes out, and to come out.</summary>
    [Min(0f)] public float chipInsertSeconds = 0.35f, chipReadSeconds = 1.1f, chipResultSeconds = 1.2f, chipEjectSeconds = 0.35f;

    /// <summary>Seconds each line stays on the reader's one-line readout before the next (it cycles MISMATCH and each differing line).</summary>
    [Min(0.3f)] public float chipLineSeconds = 1.8f;

    /// <summary>The UV torch's cone on the desk: its radius in metres.</summary>
    [Min(0.01f)] public float uvConeRadius = 0.075f;

    /// <summary>How the held torch is held (Saleh 2026-10-18: "the mouse should be on the base not the light"): the pointer holds its grip this high over the desk (metres), its lens pointing away from the chair this many degrees below the level, so its cone lands ahead of the pointer (UvCone.Ahead: height / tan(tilt) ahead).</summary>
    [Min(0f)] public float uvHoldHeight = 0.14f;

    /// <inheritdoc cref="uvHoldHeight"/>
    [Range(10f, 80f)] public float uvHoldTilt = 40f;

    /// <summary>The desk notes by each machine on its first day: UI string keys (world_source.json ui.strings).</summary>
    public string uvHintKey = "desk.uvHint", chipHintKey = "desk.chipHint";

    /// <summary>Where the UV torch's first-day note floats: its place in the desk frame (metres right of the mat's centre, metres away from the chair) and its height over the desk. Clear of the keyboard, the PC's base and the open rulebook folder's rest (on the mat's near edge, below the folder). Nearer the camera's line (x -0.14) so the card faces it with little slant: at x -0.30 its left foot ran off the 1920x1080 frame (sweep 2 rest uv-note-screen-edge).</summary>
    public Vector2 uvNoteAt = new Vector2(-0.14f, -0.72f);

    /// <inheritdoc cref="uvNoteAt"/>
    [Min(0f)] public float uvNoteLift = 0.145f;

    /// <summary>Where the chip reader's first-day note floats, as <see cref="uvNoteAt"/>: just below the mat right of the UV note, clear of the reader's READY readout (it lay across it and ran off the screen when it floated over the reader, audit ui-text-03).</summary>
    public Vector2 chipNoteAt = new Vector2(0.42f, -0.60f);

    /// <inheritdoc cref="uvNoteLift"/>
    [Min(0f)] public float chipNoteLift = 0.145f;

    [Header("The upgrades' desk objects (the desk machines spec §4)")]
    /// <summary>The upgrades' objects' size against their models' life size (a little smaller than the machines': they share the desk's edges with the art's props).</summary>
    [Min(0.1f)] public float upgradeScale = 1.25f;

    /// <summary>How far below the office camera's forward (degrees, the art's pose) the desk still fills the view: on a screen narrower than 16:9 the office view widens toward the 16:9 width and tilts down, its top edge kept, no further than this (LensFit; past it the floor under the desk shows).</summary>
    [Range(0f, 89f)] public float officeViewBottom = 42f;

    /// <summary>Seconds a refused press's note, or the counter's "Stamp the passport first", stays up.</summary>
    [Min(0.5f)] public float stampNoteSeconds = 2.5f;

    [Header("The desk's plan (the desk layout spec): every bay, the office view's framing")]
    /// <summary>Where every machine, upgrade's object, tool, shelf and decoration stands, in the desk's own frame, and the office camera's framing (DeskLayoutSettings).</summary>
    public DeskLayoutSettings layout = new DeskLayoutSettings();

    [Header("Desk view (piece 10)")]
    /// <summary>The camera tilted forward over the desk (a click on the mat): how far it moves from the art office's view (forward and up, metres), how much further it pitches than aiming at the mat's centre (degrees), and the blend's seconds (a cut under Reduced Motion).</summary>
    public DeskViewTuning deskView = new DeskViewTuning();

    [Header("Anime hall (the art's SetTime hook, AnimeHallShiftLink)")]
    /// <summary>Shift progress (0 opening, 1 closing) at which the anime hall's daylight starts turning to evening (the crowds' curve, CrowdPaletteBlend).</summary>
    [Range(0f, 1f)] public float hallEveningStartsAt = 0.5f;

    /// <summary>Shift progress at which the anime hall shows its full evening.</summary>
    [Range(0f, 1f)] public float hallEveningFullAt = 0.9f;

    /// <summary>The hall calendar's ink by day (its date on the art's paper, AnimeHallShiftLink): black, so it still reads 4.5:1 on screen as the evening dims the paper toward the switch (the art's own dark grey reads under 4.5:1 from an evening of 0.44).</summary>
    public Color hallCalendarDayInk = Color.black;

    /// <summary>The hall calendar's ink once the evening has dimmed its paper (from hallCalendarEveningInkFrom on): white, 10:1 on the full evening's paper.</summary>
    public Color hallCalendarEveningInk = Color.white;

    /// <summary>The evening blend (0 morning to 1 full evening: the hall's SetTime) from which the calendar takes its evening ink: where its paper reads as well under either ink, near a luminance of 0.18 on screen (the project draws in linear colour); measured in the hall, both inks read 4.5:1 or better only from 0.548 to 0.562 of the blend.</summary>
    [Range(0f, 1f)] public float hallCalendarEveningInkFrom = 0.555f;

    [Header("Anime hall: the Departure Board and the portal rings (the portals spec v3 BD2, VX1-VX7)")]
    /// <summary>The board's rows' ink (FFF2D9, the ivory of the hall's other glasses; the text is unlit, the display darkens with the evening, so its contrast only rises).</summary>
    public Color hallBoardInk = new Color(1f, 0.949f, 0.851f, 1f);

    /// <summary>The ink of the board's state words (CLOSED, UNDER MAINTENANCE, NO ROUTE): an amber-red (5.9:1 on the display by day as drawn, more as the evening darkens it).</summary>
    public Color hallBoardStateInk = new Color(1f, 0.62f, 0.4f, 1f);

    /// <summary>The share of the display's width and height the rows keep clear on each side (so they stay below the claim strip).</summary>
    [Range(0f, 0.45f)] public float hallBoardInset = 0.08f;

    /// <summary>The hall drawing the rings are painted in (its id in the hall's AnimeHallPresentation): each ring's vortex sits on its opening, read in this drawing's canvas pixels (HallPortalLayers.opening); without it the vortex falls back on the ring layer's opaque rect.</summary>
    public string hallPortalDrawing = "62 Approved deeper architecture";

    /// <summary>Each portal's art layers by their ids in the hall's AnimeHallPresentation (a renamed or renumbered layer is an edit here) and its opening in the drawing (Saleh's demo 1018a: "the vfx for portals ... is not even alligned"): the opening and its fence's top rail are measured on the drawing, the bay, ring and glass layers are the fallback without it.</summary>
    public HallPortalLayers[] hallPortalLayers =
    {
        new HallPortalLayers(1, "38 Portal 01 front secure bay", "39 Portal 01 front metal ring", "53 Portal 01 front painted glass", new Vector4(1096f, 488f, 49f, 56f), 478f),
        new HallPortalLayers(2, "40 Portal 02 rear left secure bay", "41 Portal 02 rear left metal ring", "54 Portal 02 rear left painted glass", new Vector4(968f, 364f, 25f, 23f), 364f),
        new HallPortalLayers(3, "42 Portal 03 rear right secure bay", "43 Portal 03 rear right metal ring", "55 Portal 03 rear right painted glass", new Vector4(1210f, 363f, 25f, 23f), 364f),
        new HallPortalLayers(4, "44 Portal 04 upper left secure bay", "45 Portal 04 upper left metal ring", "56 Portal 04 upper left painted glass", new Vector4(1762f, 213f, 16f, 41f), 203f),
        new HallPortalLayers(5, "46 Portal 05 upper right secure bay", "47 Portal 05 upper right metal ring", "57 Portal 05 upper right painted glass", new Vector4(2003f, 213f, 28f, 50f), 206f),
    };

    /// <summary>The vortex of an open departure ring (cyan) and of the Return Gate (amber), and how they move.</summary>
    public PortalVortexTuning hallPortalVortex = new PortalVortexTuning();

    /// <summary>A departure's flare: seconds, up and down (with reduced motion: one step up, then down at its end).</summary>
    [Min(0.05f)] public float hallPortalPulseSeconds = 0.8f;

    [Header("Anime hall: the swappable slots (the hall slots spec)")]
    /// <summary>The hall's swappable slots (Assets/Data/Config/HallSlots_Default.asset): the binder's HallSlotsLink swaps their art as the hall's variables shift; none: the hall stays as painted.</summary>
    public HallSlotsSO hallSlots;

    [Header("The stability monitor (Saleh 2026-10-07: \"the timeline helix needs to be bigger; the screen itself is too small\")")]
    /// <summary>How many times its art size the stability monitor is drawn (the binder grows the art's monitor parts and its stability text at load, so the Helix River on its glass grows with them; 1: as the art draws it). The river is drawn by its shader per pixel, so it stays sharp at any size.</summary>
    [Min(1f)] public float stabilityMonitorScale = 13f;

    /// <summary>The point of the monitor that stays put while it grows, as shares of its bounds (x left to right, y bottom to top): near its bottom left of centre, so it grows up and to both sides and keeps its left edge on the screen.</summary>
    public Vector2 stabilityMonitorPivot = new Vector2(0.45f, 0.1f);

    [Header("AVAILABLE sign")]
    /// <summary>The caption the game writes on the AVAILABLE sign's label (the art's NEXT sign; "AVAILABLE"): a UI string key (world_source.json ui.strings).</summary>
    public string readyCaptionKey = "desk.readyCaption";

    /// <summary>The caption's ink while the desk is available or invites its first press (AvailableSignLink): dark green, because the art's sign plate is pale green (about 184,198,127), so the art's own pale ink did not read (ui-text-04: 9.5:1 here, against about 1.5:1).</summary>
    public Color readyLitInk = new Color(0.03f, 0.13f, 0.06f, 1f);

    /// <summary>The caption's ink while the desk is paused (the shift's start, a break, after closing; AvailableSignLink): the lit ink turned up toward the plate, like an unlit sign, that still reads on the pale plate (4.6:1 against the lit ink's 9.5:1; pinned by AvailableSignInkTests).</summary>
    public Color readyPausedInk = new Color(0.27f, 0.3f, 0.2f, 1f);

    /// <summary>The AVAILABLE caption's invitation before the shift opens (AvailableSignLink): one beat of its gentle pulse between the paused and the lit ink, in seconds.</summary>
    [Min(0.1f)] public float readyInviteSeconds = 1.6f;
}

/// <summary>One portal's art layers in the anime hall (DeskConfigSO.hallPortalLayers), by their AnimeHallPresentation ids.</summary>
[System.Serializable]
public sealed class HallPortalLayers
{
    /// <summary>The portal's number (agency.portals[].number).</summary>
    public int portal;

    /// <summary>The secure bay's layer (its fence and panels stand in front of the ring's lower half); the effect draws at its order less one.</summary>
    public string bay;

    /// <summary>The metal ring's layer (the gate frame, with the wall and bay pixels around it): never tinted; its opaque rect places the effect.</summary>
    public string ring;

    /// <summary>The painted glass's layer (drawn over the effect; listed so a renamed layer is one edit here).</summary>
    public string glass;

    /// <summary>The ring's opening in DeskConfigSO.hallPortalDrawing's canvas pixels (top-left origin): its centre (x, y) and radii (z across, w up), measured on the painting so the vortex sits exactly in the ring; a radius of 0 falls back on the ring layer's rect.</summary>
    public Vector4 opening;

    /// <summary>The canvas row of the bay's glass fence's top rail across the opening (the vortex shows through the glass below it); 0: no fence in front.</summary>
    public float fenceY;

    /// <summary>An empty entry (for the serializer and the inspector).</summary>
    public HallPortalLayers()
    {
    }

    /// <summary>A portal's layers and its opening on the drawing.</summary>
    public HallPortalLayers(int portal, string bay, string ring, string glass, Vector4 opening, float fenceY)
    {
        this.portal = portal;
        this.bay = bay;
        this.ring = ring;
        this.glass = glass;
        this.opening = opening;
        this.fenceY = fenceY;
    }
}

/// <summary>The portal rings' vortex (DeskConfigSO.hallPortalVortex; PortalEffect, the shader TimeDesk/PortalGlow): its two palettes, its swirl, sparkles and ring glow, its iris and its night (HallLightingRig.PortalNight).</summary>
[System.Serializable]
public sealed class PortalVortexTuning
{
    /// <summary>An open departure ring's tones, deep to light, and its rim and ring glow: cel cyans (the UI kit's slate under them).</summary>
    public Color departureDeep = new Color(0.12f, 0.2f, 0.42f), departureMid = new Color(0.16f, 0.55f, 0.82f), departureLight = new Color(0.6f, 0.93f, 1f), departureRim = new Color(0.92f, 1f, 1f);

    /// <summary>The Return Gate's tones and rim: cel ambers (the kit's oxblood under them).</summary>
    public Color returnDeep = new Color(0.42f, 0.13f, 0.12f), returnMid = new Color(0.9f, 0.45f, 0.14f), returnLight = new Color(1f, 0.8f, 0.42f), returnRim = new Color(1f, 0.96f, 0.8f);

    /// <summary>The ink line inside the rim (the kit's ink, #2B1C24).</summary>
    public Color ink = new Color(0.169f, 0.11f, 0.141f);

    /// <summary>How many swirl arms a departure ring has, and the Return Gate.</summary>
    [Range(1, 8)] public int departureArms = 3, returnArms = 2;

    /// <summary>How far the arms wind from the rim to the core (turns; the Return Gate's wind the other way, inward).</summary>
    [Range(0f, 6f)] public float twist = 1.6f;

    /// <summary>How fast the swirl turns (degrees a second; still with reduced motion).</summary>
    public float spinDegrees = 40f;

    /// <summary>How fast the sparkles drift to the core (rows a second; still with reduced motion).</summary>
    [Range(0f, 3f)] public float sparkleDrift = 0.35f;

    /// <summary>How many of the sparkle cells hold a star (0 to 1; the night adds up to half again).</summary>
    [Range(0f, 1f)] public float sparkleDensity = 0.45f;

    /// <summary>The ring glow's strength: the light tone added on the inner lip of the ring around the opening.</summary>
    [Range(0f, 2f)] public float ringGlow = 0.45f;

    /// <summary>The vortex's opacity over the wall seen through the ring, and through the bay's glass.</summary>
    [Range(0f, 1f)] public float opacity = 0.94f, glassOpacity = 0.72f;

    /// <summary>Brightness over the tones (unlit: it glows through the evening), and the night's extra share.</summary>
    [Range(0.5f, 2f)] public float brightness = 1.1f;

    /// <summary>How much brighter the vortex reads at full night (HallLightingRig.PortalNight).</summary>
    [Range(0f, 1f)] public float nightBoost = 0.35f;

    /// <summary>Seconds the iris takes to spring open (or shut) when a ring's state changes (at once with reduced motion).</summary>
    [Min(0f)] public float irisSeconds = 0.7f;
}
