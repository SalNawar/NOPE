using UnityEngine;

/// <summary>How the switchboard makes a connection (SwitchboardConfigSO.look). Serialized: append only.</summary>
public enum SwitchboardLook
{
    /// <summary>LOOP_v5 on the v3 board: PLACE, PERIOD and power cords plugged by hand.</summary>
    Classic = 0,

    /// <summary>The Stargate dialer (Saleh 2026-11-07; the director's D1): a dial per portal, its ring turned to the emblem and the era, power cells carried to its cradle.</summary>
    Stargate = 1
}

/// <summary>
/// The portal switchboard's knobs (LOOP_v5; Saleh's numbers where he gave
/// them, ours otherwise, see docs/pending/SWITCHBOARD.md): the rules'
/// timings and bonus, which modules each day opens, the day-1 hint card,
/// how the view eases in, how the cords hang and seat, MASTER's weight and
/// where the painted board sits on the office view. Loaded from
/// Resources/SwitchboardConfig (SwitchboardView); without the asset the
/// view runs on these defaults.
/// </summary>
[CreateAssetMenu(menuName = "TimeDesk/Switchboard Config", fileName = "SwitchboardConfig")]
public sealed class SwitchboardConfigSO : ScriptableObject
{
    /// <summary>Where the view loads the asset from (Resources).</summary>
    public const string ResourcePath = "SwitchboardConfig";

    [Header("Look")]
    /// <summary>How a connection is made: Stargate, the dialer (Saleh 2026-11-07: "a switchboard that is intresting ( my friends suggested something based on stargate)"); Classic, LOOP_v5's cords. One knob reverts the board.</summary>
    public SwitchboardLook look = SwitchboardLook.Stargate;

    [Header("Rules")]
    /// <summary>Real seconds a locked-in route calibrates while powered (Saleh: 20 s, real seconds).</summary>
    public float calibrationSeconds = 20f;

    /// <summary>Seconds a popped fuse keeps its module dark (Saleh: time only).</summary>
    public float fuseSeconds = 2f;

    /// <summary>Credits per extra traveller in one group sent (small).</summary>
    public int bonusPerExtraTraveller = 5;

    /// <summary>Credits a waiting call costs per second it waits (the wait fee; mild, Saleh tunes it; 0 = off). 0.05 = 3 credits for a minute.</summary>
    public float waitFeePerSecond = 0.05f;

    /// <summary>Seconds a call waits before it pays the long-wait rate (a large penalty for long delays).</summary>
    public float longWaitSeconds = 60f;

    /// <summary>The wait fee's multiplier once a call has waited longSeconds (1 = no escalation). 5 = 15 credits a minute per traveller.</summary>
    public float longWaitMultiplier = 5f;

    /// <summary>How many power cords the Classic board has (Saleh: power is the cable you keep moving).</summary>
    public int powerCords = 2;

    /// <summary>A fresh call's blink rate (blinks a second).</summary>
    public float blinkHz = 0.5f;

    /// <summary>The fastest blink, after blinkRampSeconds of waiting.</summary>
    public float blinkHzMax = 1f;

    /// <summary>Seconds from the fresh blink to the fastest.</summary>
    public float blinkRampSeconds = 90f;

    [Header("Ramp")]
    /// <summary>The first day each module (01 first) is in service; 0 = never (04 and 05 wear their LOCKED and OUT OF SERVICE placards on the plate).</summary>
    public int[] moduleFromDay = { 1, 3, 5, 0, 0 };

    /// <summary>The last day the in-world hint card hangs on the board.</summary>
    public int hintUntilDay = 1;

    [Header("View")]
    /// <summary>Seconds the view takes to turn to the board and back (cut under Reduced Motion).</summary>
    public float easeSeconds = 0.45f;

    /// <summary>The painted board on the office view (the desk v3 painting at 16:9; viewport, 0 to 1 from the bottom left): the click area and the start of the turn.</summary>
    public Rect wallRect = new Rect(0.867f, 0.324f, 0.133f, 0.296f);

    /// <summary>Where the office view shows a waiting call: the painted board's top lamp (viewport at 16:9). The art desk's: under the painted desk the board on the wall lights its own lamps.</summary>
    public Vector2 wallLamp = new Vector2(0.889f, 0.574f);

    /// <summary>The board on the painted booth's wall: its plate's tint, the desk v3 bake's median grade (export v3 README, D1: the v3 painting over the v2 one, about -0.45 stop and warmer), since the plate is painted at the v2 paintings' light. To tune in Unity against office_bars_v1.png.</summary>
    public Color wallGrade = new Color(0.761f, 0.747f, 0.650f, 1f);

    /// <summary>A call's soft buzz repeats every this many seconds while one waits (0: only when it comes in).</summary>
    public float reminderBuzzSeconds = 25f;

    /// <summary>The last seconds of a calibration that tick.</summary>
    public int tickLastSeconds = 3;

    [Header("Cords")]
    /// <summary>How much longer than the gap between its plugs a cord is (plate pixels): how far it hangs.</summary>
    public float cordSlack = 40f;

    /// <summary>How far a cord runs along its plugs' axis before it turns (a share of the gap between its plugs).</summary>
    public float cordReach = 0.3f;

    /// <summary>The longest that run gets (plate pixels).</summary>
    public float cordReachMax = 120f;

    /// <summary>The cord's rubber width (plate pixels).</summary>
    public float cordWidth = 8f;

    /// <summary>Points along each drawn cord.</summary>
    public int cordSegments = 28;

    /// <summary>A dropped plug seats in a socket within its hit radius times this.</summary>
    public float snapMagnet = 1.5f;

    /// <summary>A plug's size in a module's socket (the art: 0.85; full size on the destinations' and the power row's jacks).</summary>
    public float moduleScale = 0.85f;

    /// <summary>A held plug's size (lifted toward the eye).</summary>
    public float heldScale = 1.12f;

    [Header("Dialer (look Stargate)")]
    /// <summary>The power cells in the rack (D1's "Move the units"; 4, the count Saleh picked on 2026-10-25: with 2 an Ancient route, 3 bars, could never open).</summary>
    public int powerCells = 4;

    /// <summary>The slots of a dial's cradle: one cell a slot, one bar a cell.</summary>
    public int cradleSlots = 3;

    /// <summary>The bars a route of each era needs (Ancient, Medieval, Early modern, Industrial, Modern: D1's 3, 2, 2, 1, 1).</summary>
    public int[] eraBars = { 3, 2, 2, 1, 1 };

    /// <summary>Seconds the ring takes to ease into its detent once let go (D1: a 120 to 200 ms spring; it follows the hand on the same spring).</summary>
    [Range(0.05f, 0.4f)] public float ringSettleSeconds = 0.16f;

    /// <summary>Seconds a let-go cell takes to seat in its cradle slot.</summary>
    public float cellSeatSeconds = 0.12f;

    /// <summary>How far a seated cell settles into its slot (plate pixels: D1's 2 px).</summary>
    public float cellSettlePixels = 2f;

    /// <summary>Seconds an engaged chevron's flash takes to fade to its steady light (the calibration's strobe; none under Reduced Motion).</summary>
    public float chevronFlashSeconds = 0.45f;

    /// <summary>The red flicker of a failed lock (a wrong era) while the fuse is out (blinks a second; under 2, the flicker rule).</summary>
    public float fuseFlickerHz = 1f;

    /// <summary>The open gate's horizon (the hub fills with it as the route goes live).</summary>
    public Color horizonColour = new Color(0.62f, 0.86f, 1f, 1f);

    /// <summary>The hidden routes (D54 c2): a nation and era no traveller calls. Dialed and pulled, one opens with the amber horizon and "+0 SENT", pays nothing, costs nothing, and the next morning's paper notes it.</summary>
    public SecretRoute[] secretRoutes =
    {
        new SecretRoute { nation = "egypt", era = 4 },
        new SecretRoute { nation = "japan", era = 0 },
        new SecretRoute { nation = "iraq", era = 2 },
    };

    /// <summary>The horizon of a secret route.</summary>
    public Color secretHorizonColour = new Color(0.95f, 0.72f, 0.42f, 1f);

    [Header("MASTER")]
    /// <summary>How far down MASTER must be let go for the pull to count (the portals spec: before 80 % it does nothing).</summary>
    [Range(0.5f, 1f)] public float masterCommitAt = 0.8f;

    /// <summary>MASTER's pull: the degrees its arm turns toward the viewer from rest (up) to pulled home (90: the handle ends on the pivot; above about 92 it leaves the MASTER panel at the bottom).</summary>
    [Range(60f, 92f)] public float masterPullDegrees = 70f;

    /// <summary>Where through its swing MASTER starts to resist the hand (0 to 1 of the pull).</summary>
    [Range(0f, 1f)] public float masterResistFrom = 0.6f;

    /// <summary>How much of the hand's way MASTER's arm follows once it resists (1: no resistance; the hand must go masterResistFrom + (masterCommitAt - masterResistFrom) / this of the pull to throw it).</summary>
    [Range(0.2f, 1f)] public float masterResistGain = 0.6f;

    /// <summary>MASTER's spring stiffness (its weight under the hand).</summary>
    public float leverStiffness = 260f;

    /// <summary>MASTER's damping ratio (below 1 it swings back past rest).</summary>
    public float leverDamping = 0.55f;

    /// <summary>MASTER's mass (heavier lags the hand more).</summary>
    public float leverMass = 1.6f;

    /// <summary>The board's shake when MASTER clunks home (plate pixels; none under Reduced Motion).</summary>
    public float clunkShake = 4f;

    /// <summary>Seconds a pull with nothing ready shows what the dial lacks (its display's two words in red, that part blinking; MASTER springs back up).</summary>
    [Min(0.5f)] public float wrongPullSeconds = 3f;

    /// <summary>The board's shake when a fuse pops (plate pixels).</summary>
    public float fuseShake = 7f;

    /// <summary>True when the board is the dialer (look Stargate).</summary>
    public bool Dialer => look == SwitchboardLook.Stargate;

    /// <summary>The rules from the knobs: the dialer's cells, cradle, era bars, MASTER as the final lock and one dial per route; else the Classic board's cords.</summary>
    public SwitchboardRules Rules() => new SwitchboardRules
    {
        CalibrationSeconds = calibrationSeconds,
        FuseSeconds = fuseSeconds,
        BonusPerExtraTraveller = bonusPerExtraTraveller,
        WaitFeePerSecond = waitFeePerSecond,
        LongWaitSeconds = longWaitSeconds,
        LongWaitMultiplier = longWaitMultiplier,
        PowerCords = Dialer ? powerCells : powerCords,
        BlinkHz = blinkHz,
        BlinkHzMax = blinkHzMax,
        BlinkRampSeconds = blinkRampSeconds,
        ModuleFromDay = moduleFromDay != null ? (int[])moduleFromDay.Clone() : new int[0],
        PeriodBars = Dialer && eraBars != null ? (int[])eraBars.Clone() : new int[0],
        CellsPerModule = Dialer ? Mathf.Max(1, cradleSlots) : 1,
        MasterNeedsPower = Dialer,
        PlaceTakesOnePlug = !Dialer,
    };
}
