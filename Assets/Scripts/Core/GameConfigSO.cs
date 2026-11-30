// ReSharper disable InconsistentNaming
using UnityEngine;

/// <summary>
/// Central gameplay tuning (economy, citations, stability).
/// Referenced by RunConfigSO so all systems read one source of truth.
/// </summary>
[CreateAssetMenu(fileName = "GameConfig_", menuName = "TimeDesk/Game Config", order = 2)]
public sealed class GameConfigSO : ScriptableObject
{
    [Header("First traveller")]
    /// <summary>True: slot 1 of day 1 is an honest traveller with valid papers, so the tutorial teaches the approve first (FirstCase; Saleh 2026-11-11).</summary>
    public bool firstCaseClean = true;

    [Header("City weather")]
    /// <summary>The share of days that rain on the city (CityWeather.Rains: the day's seed draws Clear or Rain; 0: always clear).</summary>
    [Range(0f, 1f)]
    public float rainChance = 0.3f;

    /// <summary>The share of days that rain when the timeline is fully unstable (CityWeather.Chance blends from <see cref="rainChance"/> at 100 % stability to this at 0 %).</summary>
    [Range(0f, 1f)]
    public float rainChanceUnstable = 1f;

    [Header("Pay")]
    /// <summary>Base pay for a correct send (multiplied by WorldState.payRateMultiplier).</summary>
    [Min(0)]
    public int basePayPerCorrect = 10;

    /// <summary>Extra pay for correctly handling a legendary case.</summary>
    [Min(0)]
    public int legendaryBonusPay = 15;

    /// <summary>Extra pay for a right detention (a traveller who breaks the law; Saleh: DETAIN gets a real payoff).</summary>
    [Min(0)]
    public int detainBonusPay = 10;

    [Header("Citations (one penalty per wrong decision)")]
    /// <summary>Wrong decisions per day forgiven with a warning only (no money penalty; the slip says so); 0 fines every mistake (Saleh: "one free warning but configurable and tunable").</summary>
    [Min(0)]
    public int freeWarningsPerDay = 1;

    /// <summary>
    /// The one money penalty for a wrong decision past the free warnings: a
    /// wrong accept, a wrong deny or an unproven denial, whatever the fault,
    /// the same every time (VerdictRules.WrongDecisionPenalty; redesign phase 23).
    /// </summary>
    [Min(0)]
    public int wrongDecisionPenalty = 10;

    [Header("Strandings and the waiver (the endings and strandings spec, Saleh's answers 2026-09-30)")]
    /// <summary>
    /// The stranding fine the agency's failure report charges the desk for a
    /// stranded traveller who had no valid signed waiver on file (Saleh's Q10 =
    /// D: a separate amount, chosen knowingly as the one exception to the
    /// one-penalty rule; no free warning applies). 0 turns it off.
    /// </summary>
    [Min(0)]
    public int strandingFine = 100;

    /// <summary>What a personality's tilt multiplies its stranding fate's weight by (Personality.strandingFate; the spec's §6.2: 2 doubles it; 1 tilts nothing).</summary>
    [Min(0f)]
    public float strandingFateTilt = 2f;

    /// <summary>The shift minutes a waiver signed from the desk's pad takes (Saleh's Q15 = A: time only, about one question's worth; ShiftClock.Spend).</summary>
    [Min(0f)]
    public float waiverSignMinutes = 5f;

    [Header("Evidence (deny gating)")]
    /// <summary>
    /// When true, denying a liar without documented scanner evidence earns a
    /// citation + deduction even though the visitor really was lying.
    /// </summary>
    public bool requireEvidenceToDeny = true;

    [Header("Shift clock")]
    /// <summary>Hour the booth opens on the standard day (0-23): every day whose plan authors no hours of its own (world_source.json days[].shiftStart). The clock shows the day's opening during the briefing and starts at Start Shift.</summary>
    [Range(0, 23)]
    public int shiftStartHour = 9;

    /// <summary>Hour the booth closes on the standard day (1-24, after the opening hour). No new traveller is called after the day's closing.</summary>
    [Range(1, 24)]
    public int shiftEndHour = 17;

    /// <summary>Real seconds a whole shift lasts, whatever the day's hours span (the Papers, Please-style time pressure; a longer span runs the clock faster).</summary>
    [Min(10f)]
    public float shiftRealSeconds = 480f;

    /// <summary>The shortest a day's authored hours may last, in hours (Generate World and the validator, ShiftHours.Problems).</summary>
    [Min(1)]
    public int shiftMinHours = 4;

    /// <summary>The longest a day's authored hours may last, in hours (Generate World and the validator, ShiftHours.Problems).</summary>
    [Min(1)]
    public int shiftMaxHours = 12;

    /// <summary>What Home's backdrop is multiplied by after a shift that closed at midnight; a shift closing at the standard hour leaves it white, one between is blended (ShiftHours.Lateness: the late shifts send the clerk home in deep night).</summary>
    public Color homeDeepNightTint = new Color(0.55f, 0.58f, 0.78f, 1f);

    /// <summary>
    /// The standard day's hours (<see cref="shiftStartHour"/> to
    /// <see cref="shiftEndHour"/>), which a day without its own keeps;
    /// without a config, the field defaults (09:00 to 17:00).
    /// </summary>
    public static ShiftHours Standard(GameConfigSO config)
    {
        if (config != null)
            return new ShiftHours(config.shiftStartHour * 60, config.shiftEndHour * 60);

        // Defaults live in the field initializers: read them from a throwaway instance.
        GameConfigSO defaults = CreateInstance<GameConfigSO>();
        ShiftHours hours = Standard(defaults);
        if (Application.isPlaying)
            Destroy(defaults);
        else
            DestroyImmediate(defaults);
        return hours;
    }

    [Header("Timeline stability (x.xx, changes compound)")]
    /// <summary>
    /// The share of stability one point of change moves (StabilityRules.Apply;
    /// redesign phase 23 part 1b): a loss takes rate x points of the current
    /// value, a gain closes rate x points of the gap to 100, so changes are
    /// small and compound. 0.005 = 0.5 % a point.
    /// </summary>
    [Range(0f, 0.05f)]
    public float stabilityChangeRate = 0.005f;

    /// <summary>Points of change a wrong decision costs (5 at 0.5 % a point: 2.5 % of the current stability).</summary>
    [Min(0f)]
    public float stabilityLossPerWrong = 5f;

    /// <summary>Extra points a wrong decision on a premade costs (Saleh: "this is a different consequence").</summary>
    [Min(0f)]
    public float extraStabilityLossLegendary = 10f;

    /// <summary>Points of change a correct decision gains, closing a share of the gap to 100 (usually 0).</summary>
    [Min(0f)]
    public float stabilityGainPerCorrect = 0f;

    /// <summary>At or below this stability, the player is fired (run over). Compounding losses never reach 0, so the line sits above it (set with the balance simulation).</summary>
    [Range(0f, 100f)]
    public float firedAtStability = 60f;

    /// <summary>The Helix River's CRT starts glitching this many points above the firing line, and glitches fully at it (HelixRiver).</summary>
    [Min(0f)]
    public float stabilityWarningMargin = 10f;

    /// <summary>The Helix River's screen flickers within this many points above the firing line (StabilityRules.Band's critical band).</summary>
    [Min(0f)]
    public float stabilityCriticalMargin = 3f;

    [Header("Portal wear (gameplay-progression-23; mild defaults, Saleh tunes them)")]
    /// <summary>Uses a repaired portal takes before it may fail (PortalWear.MistakePercent): each accepted traveller who leaves through it adds one.</summary>
    [Min(0)]
    public int portalWearLimit = 40;

    /// <summary>Percent chance a use fails for each use of wear above the limit.</summary>
    [Min(0)]
    public int portalMistakePercentPerUse = 2;

    /// <summary>The most the chance of a failed use can reach, in percent.</summary>
    [Range(0, 100)]
    public int portalMistakeCap = 30;

    /// <summary>Points of stability a failed use costs (like a wrong decision, StabilityRules.Apply; a wrong decision costs 5).</summary>
    [Min(0f)]
    public float portalMistakePoints = 3f;

    /// <summary>What the paid service costs in Orders: it clears a portal's wear and puts the portal under maintenance for the next day.</summary>
    [Min(0)]
    public int portalServiceCost = 80;

    [Header("Endings")]
    /// <summary>At or below this money total, the player goes bankrupt (run over).</summary>
    public int bankruptcyMoneyThreshold = -100;

    [Header("Timeline dominance")]
    /// <summary>Top N attributes per profile counted as DOMINANT (big effects).</summary>
    [Min(0)]
    public int dominantPerProfile = 1;

    /// <summary>Next N attributes per profile counted as SUPPORTING (small effects).</summary>
    [Min(0)]
    public int supportingPerProfile = 2;

    [Header("History")]
    /// <summary>Influence a nation needs, strictly above this, to start leading the timeline (and open its Future).</summary>
    public float leaderFloor = 4f;

    /// <summary>A leader loses the lead when its influence falls to this or below (kept below leaderFloor, so a one-send dip does not flip the Future).</summary>
    public float leaderKeepFloor = 2f;

    /// <summary>A challenger replaces the leader only when its influence exceeds the leader's by more than this.</summary>
    [Min(0f)]
    public float leaderMargin = 2f;

    /// <summary>How often the same (true home, claimed place) pair must be accepted before its carry latches.</summary>
    [Min(1)]
    public int carryThreshold = 1;

    /// <summary>The fact an accepted liar carries from their true home into the claimed place (one of the five editable categories).</summary>
    public ClueCategory carryCategory = ClueCategory.Technology;

    /// <summary>Most templated history news lines a night (the leader's first, then carries).</summary>
    [Min(1)]
    public int maxHistoryNewsPerNight = 3;

    [Header("Recurring faces (wave 5, lesson 9)")]
    /// <summary>The chance a generated traveller the clerk denies comes back on a later day, same name and face (Returns.Plan; a premade's returns are the day plans'; a traveller comes back once at most; days[].returns caps a day's returning travellers).</summary>
    [Range(0f, 1f)]
    public float returnChance = 0.4f;

    /// <summary>The fewest days after the denial a traveller may come back (1: the next day).</summary>
    [Min(1)]
    public int returnAfterDaysMin = 1;

    /// <summary>The most days after the denial a traveller may come back; they give up after it (read as at least returnAfterDaysMin).</summary>
    [Min(1)]
    public int returnAfterDaysMax = 3;

    /// <summary>The share of returning travellers who come back with corrected papers (honest this time); the rest come back with a new story (every roll made again).</summary>
    [Range(0f, 1f)]
    public float returnCorrectedChance = 0.5f;

    [Header("World (the endings spec §4, §8.2)")]
    /// <summary>The "as you found it" outcome's head start on every factor answered by pulls: the world's inertia (WorldPulls.Lead).</summary>
    [Min(0f)]
    public float worldStatusQuoWeight = DefaultWorldStatusQuoWeight;

    /// <summary>How far ahead an outcome must be to lead its factor (else the factor is split between the top two), and how far another must pass a held lead to take it (WorldPulls.Lead).</summary>
    [Min(0f)]
    public float worldLeadMargin = DefaultWorldLeadMargin;

    /// <summary>A denial's pull toward each factor's "as you found it" outcome: the past stays untouched (WorldPulls.ForDenial). Small: a shift denies many, and at the spec's first cut (0.5) no simulated run ever left 2150 as it found it (balance 2026-09-30).</summary>
    [Min(0f)]
    public float worldDenialPull = 0.05f;

    /// <summary>A rich tourist's scale on their role's pull (a holiday leaves a lighter mark; WorldPulls.KindScale).</summary>
    [Min(0f)]
    public float worldKindScaleRich = 0.5f;

    /// <summary>A poor tourist's scale on their role's pull.</summary>
    [Min(0f)]
    public float worldKindScalePoor = 0.5f;

    /// <summary>A labourer's scale on their role's pull.</summary>
    [Min(0f)]
    public float worldKindScaleLabourer = 1f;

    /// <summary>A displaced person's scale on their role's pull (they go home for good).</summary>
    [Min(0f)]
    public float worldKindScaleDisplaced = 1f;

    /// <summary>The default of <see cref="worldStatusQuoWeight"/> (the endings spec's first cut), also used without a config.</summary>
    public const float DefaultWorldStatusQuoWeight = 6f;

    /// <summary>The default of <see cref="worldLeadMargin"/> (the endings spec's first cut), also used without a config.</summary>
    public const float DefaultWorldLeadMargin = 2f;

    /// <summary>A traveller kind's scale on their role's pull (WorldPulls.KindScale over the four knobs).</summary>
    public float WorldKindScale(TravellerKind kind) =>
        WorldPulls.KindScale(kind, worldKindScaleRich, worldKindScalePoor, worldKindScaleLabourer, worldKindScaleDisplaced);

    [Header("Home / Expenses")]
    /// <summary>Base daily living expense (rent/utilities) deducted at Home.</summary>
    [Min(0)]
    public int baseDailyExpense = 10;

    /// <summary>The sick pet's extra care a night per step of its sickness (the bill's drain line; the house's MedicalDrain ops lower it). The night's optional bills (food, heating, electricity, TV, medicine) are priced in world_source.json home.bills.</summary>
    [Min(0)]
    public int expensePerConditionPoint = 1;

    [Header("Home / Pet (the Home pet spec)")]
    /// <summary>The worst level of each of the pet's needs (hunger, cold, boredom, sickness: 0 well); the player only ever reads them in words (home.pet).</summary>
    [Min(1)]
    public int petNeedMax = 3;

    /// <summary>The pet's nightly chance (0..1) to get a step sicker when well cared for, before hunger, cold, the house and the mood.</summary>
    [Range(0f, 1f)]
    public float conditionWorsenChance = 0.15f;

    /// <summary>What each step of hunger and of cold after tonight's care adds to the pet's chance to get sicker (PetRules.SicknessChance).</summary>
    [Range(0f, 1f)]
    public float sicknessPerNeed = 0.1f;

    /// <summary>The nights in a row the pet may end at the worst of hunger, cold or sickness: the first brings the Animal Welfare Office's notice, this many take the pet (the failure ending; 0: never).</summary>
    [Min(0)]
    public int welfareNights = 2;

    /// <summary>A sick pet's nightly chance to get one step better per point of its mood (the house's and the toys' Mood ops less its boredom; PetRules.RecoveryChance). Saleh's Q3 (2026-09-29): mood both heals and keeps the household well; never shown to the player as a number.</summary>
    [Range(0f, 1f)]
    public float recoveryPerMood = 0.03f;

    /// <summary>The highest nightly recovery chance any mood gives.</summary>
    [Range(0f, 1f)]
    public float maxRecoveryChance = 0.4f;

    /// <summary>How much each point of the pet's mood lowers its nightly chance to get sicker (HomeRules.WorsenChance; Saleh's Q3).</summary>
    [Range(0f, 1f)]
    public float sicknessPerMood = 0.01f;

    /// <summary>The most the mood takes off the pet's nightly chance to get sicker.</summary>
    [Range(0f, 1f)]
    public float maxMoodSicknessCut = 0.1f;

    [Header("Home / Break-ins")]
    /// <summary>The first night someone may break in while the clerk is at work (HomeRules.BreakIn). Saleh's Q2 (2026-09-29): "it will start mid second week": day 11, the middle of days 8-14 when week one is days 1-7.</summary>
    [Min(1)]
    public int breakInFromDay = 11;

    /// <summary>The nightly chance of a break-in, before the house's locks and alarm (BreakInChance ops).</summary>
    [Range(0f, 1f)]
    public float breakInChance = 0.08f;

    /// <summary>The share of a positive wallet a break-in takes, before the strongbox (BreakInShare ops).</summary>
    [Range(0f, 1f)]
    public float breakInShare = 0.25f;

    /// <summary>The most a break-in takes, in credits.</summary>
    [Min(0)]
    public int breakInMaxLoss = 60;

    [Header("Home / Slot Machine")]
    /// <summary>Credits cost to spin the slot machine once.</summary>
    [Min(0)]
    public int slotSpinCost = 10;

    [Header("Citizen Account (redesign phase 25)")]
    /// <summary>The most days the clerk's statement keeps (WorldState.accountDays); the oldest go first.</summary>
    [Min(1)]
    public int accountDaysKept = 60;

    [Header("Controls (D13, UI-23)")]
    /// <summary>On: with a mode open (the switchboard, the city view, the wheel, inspect mode, the reading view, a held value, a window on the PC other than Settings) the first Esc backs out of it, Papers, Please's way, and Esc opens Settings only from the plain desk (EscapeChain.KeepsTheOfficeOut, PcBackOut.ClosesFront). The PC itself is left by Q or the bezel, and Esc never closes Settings, the pause it opens (R3/R4). Off: the rule of 2026-10-20, Esc keeps every mode and opens Settings.</summary>
    [Tooltip("On: the first Esc backs out of an open mode (the switchboard, the city, the wheel, inspect, the reading view, a PC window other than Settings); Esc opens Settings only from the plain desk, and on the PC Settings stays. Off: Esc keeps every mode and opens Settings.")]
    public bool escBacksOutFirst = ControlRules.EscBacksOutFirst;

    /// <summary>Warns about history knobs that would silently disable a rule.</summary>
    private void OnValidate()
    {
        if (!History.IsEditable(carryCategory))
            Debug.LogWarning($"[GameConfigSO] '{name}': carryCategory {carryCategory} is not a category history may edit, so carries would silently never record.", this);
        if (leaderKeepFloor > leaderFloor)
            Debug.LogWarning($"[GameConfigSO] '{name}': leaderKeepFloor {leaderKeepFloor} is above leaderFloor {leaderFloor} and counts as the floor (no hysteresis at the floor).", this);
        if (returnAfterDaysMax < returnAfterDaysMin)
            Debug.LogWarning($"[GameConfigSO] '{name}': returnAfterDaysMax {returnAfterDaysMax} is below returnAfterDaysMin {returnAfterDaysMin}, so a denied traveller may come back only on the first day of the window.", this);
    }
}
