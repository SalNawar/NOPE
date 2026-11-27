/// <summary>
/// Seed derivation for a run. <see cref="Day"/> is the original RunManager
/// formula (unchanged, so existing saves keep their schedules); every other
/// stream is salted through <see cref="Mix"/> so streams never replay each other.
/// </summary>
public static class Seeds
{
    /// <summary>Salt for per-traveller case-generation streams ("CASE").</summary>
    public const int CaseSalt = 0x43415345;

    /// <summary>Salt for the day's guaranteed rule-violator stream ("VIOL").</summary>
    public const int ViolatorSalt = 0x56494F4C;

    /// <summary>
    /// Salt of the retired legacy clue stream ("CLUE"; audit R3-012 removed
    /// the clue path). Kept so the salt is never reused: SeedsTests holds every
    /// salt distinct.
    /// </summary>
    public const int ClueSalt = 0x434C5545;

    /// <summary>Salt for a traveller's lie stream ("LIES").</summary>
    public const int LieSalt = 0x4C494553;

    /// <summary>Salt for a traveller's dialog stream ("DIAG").</summary>
    public const int DialogSalt = 0x44494147;

    /// <summary>Salt for a traveller's look stream ("LOOK").</summary>
    public const int LookSalt = 0x4C4F4F4B;

    /// <summary>Salt for a slot's premade roll ("LGND").</summary>
    public const int LegendarySalt = 0x4C474E44;

    /// <summary>The day's seed: same run + same day = same seed.</summary>
    public static int Day(int runSeed, int day)
    {
        unchecked
        {
            return runSeed * 397 ^ day * 7919;
        }
    }

    /// <summary>Avalanche-mixes a seed with a salt (SplitMix64 finaliser).</summary>
    public static int Mix(int seed, int salt)
    {
        unchecked
        {
            ulong z = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL + (ulong)(uint)salt;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (int)z;
        }
    }

    /// <summary>Seed for one traveller's generation stream (independent of the other slots).</summary>
    public static int ForCase(int daySeed, int caseIndex1Based) => Mix(Mix(daySeed, CaseSalt), caseIndex1Based);

    /// <summary>Seed for the day's rule-violator placement (which slots, which places).</summary>
    public static int ForViolators(int daySeed) => Mix(daySeed, ViolatorSalt);

    /// <summary>
    /// Seed for one traveller's lie stream: the liar roll, the true-home pick
    /// and the tell picks. Kept apart from the case stream so lie tuning never
    /// changes who travellers are.
    /// </summary>
    public static int ForLies(int caseSeed) => Mix(caseSeed, LieSalt);

    /// <summary>
    /// One traveller's dialog seed: every line pick is a value of it and the
    /// slot's key (Voices.Pick, OfKey; the personalities spec's V4), never a
    /// draw, apart from the case and lie streams so content never changes who
    /// travellers are or who lies, and adding a line to one slot never moves
    /// another's pick.
    /// </summary>
    public static int ForDialog(int caseSeed) => Mix(caseSeed, DialogSalt);

    /// <summary>
    /// Seed for one traveller's look draws (gender when unknown, skin, face,
    /// hair colour), apart from the case and lie streams so look tuning never
    /// changes who travellers are or who lies.
    /// </summary>
    public static int ForLooks(int caseSeed) => Mix(caseSeed, LookSalt);

    /// <summary>
    /// Seed for one slot's premade roll and pick, apart from the case stream so
    /// authoring a premade never reshuffles a day's travellers.
    /// </summary>
    public static int ForLegendary(int caseSeed) => Mix(caseSeed, LegendarySalt);

    /// <summary>Salt for a traveller's forms seed ("FORM").</summary>
    public const int FormsSalt = 0x464F524D;

    /// <summary>
    /// One traveller's forms seed (redesign phase 4, PC spec FO5): the value
    /// their papers' serials come from (FormSerials). A value, never a stream
    /// draw, so printing a serial moves no other draw.
    /// </summary>
    public static int ForForms(int caseSeed) => Mix(caseSeed, FormsSalt);

    /// <summary>Salt for the night's slot-machine spins at Home ("SLOT").</summary>
    public const int SlotSalt = 0x534C4F54;

    /// <summary>
    /// Seed for the night's slot-machine spins at Home, drawn in turn (audit
    /// R2-004: the spins were unseeded), so a run replays and Continue, which
    /// reloads Home from the save made before it, cannot reroll a spin; apart
    /// from the family's stream and the day's raw stream.
    /// </summary>
    public static int ForSlot(int daySeed) => Mix(daySeed, SlotSalt);

    /// <summary>Salt for the night's household drift at Home ("FMLY": named when the household was a family; the pet's since the Home pet spec).</summary>
    public const int FamilySalt = 0x464D4C59;

    /// <summary>
    /// Seed for the night's household drift at Home (HomeRules.Worsens, mixed
    /// with the member's place: the pet is place 0; the Home pet spec PS5),
    /// apart from the slot's stream and the day's raw stream (audit R2-008:
    /// the drift drew from its own hash of the day seed over System.Random).
    /// </summary>
    public static int ForFamily(int daySeed) => Mix(daySeed, FamilySalt);

    /// <summary>Salt for a traveller's account stream ("ACCT").</summary>
    public const int AccountSalt = 0x41434354;

    /// <summary>
    /// Seed for one traveller's agency numbers and dates (traveller types,
    /// R2 and §4.3; AgencyNumbers): for the displaced, their Displacement
    /// No., incident, found date and the certificate's Valid Until. Apart from
    /// the case and lie streams, so tuning an amount or a range never changes
    /// who travels or who lies.
    /// </summary>
    public static int ForAccount(int caseSeed) => Mix(caseSeed, AccountSalt);

    /// <summary>Salt for the run's debt-news order ("DEBT").</summary>
    public const int DebtNewsSalt = 0x44454254;

    /// <summary>
    /// Seed for the order in which the morning paper runs through the debt
    /// lines (redesign phase 13; DebtNews.Line): one stream for the whole run,
    /// apart from every day's and traveller's, so the paper never shifts who
    /// travels.
    /// </summary>
    public static int ForDebtNews(int runSeed) => Mix(runSeed, DebtNewsSalt);
    /// <summary>Salt for a traveller's fault stream ("FALT").</summary>
    public const int FaultSalt = 0x46414C54;

    /// <summary>
    /// Seed for one traveller's fault draws (traveller types L5 and §6.4): the
    /// costume roll, its variant and its source (CostumeErrors.Plan); the
    /// directive violation roll joins it before the costume roll (plan phase
    /// 9). Apart from the case, lie and look streams, so a fault never changes
    /// who travels, who lies or how they look.
    /// </summary>
    public static int ForFaults(int caseSeed) => Mix(caseSeed, FaultSalt);

    /// <summary>Salt for the day's event-placement stream ("EVNT").</summary>
    public const int EventSalt = 0x45564E54;

    /// <summary>
    /// Seed for the day's event placements (DayPlanSO.ResolveSchedule; audit
    /// R3-010: the schedule drew from an unsalted System.Random on the day's
    /// raw seed), apart from the day's raw stream and every traveller's, so
    /// placing an event never shifts who travels.
    /// </summary>
    public static int ForEvents(int daySeed) => Mix(daySeed, EventSalt);
    /// <summary>Salt for a premade's generated stand-in look ("PLOK"; days 7-15 B4).</summary>
    public const int PremadeLookSalt = 0x504C4F4B;

    /// <summary>
    /// A premade's look stream (days 7-15 B4): until the premade's art is
    /// delivered, its generated stand-in look is drawn here, seeded by the
    /// premade's id alone (Mix folded over its characters, stable in every
    /// runtime), so the same face comes back at every appearance and in every
    /// run; apart from every traveller's streams.
    /// </summary>
    public static int ForPremadeLook(string premadeId)
    {
        int seed = 0;
        foreach (char c in premadeId ?? string.Empty)
            seed = Mix(seed, c);
        return Mix(seed, PremadeLookSalt);
    }

    /// <summary>Salt for the day's stranding stream ("STRD").</summary>
    public const int StrandingSalt = 0x53545244;

    /// <summary>
    /// Seed for the day's stranding draws (traveller types S1 and §6.4;
    /// Strandings.Roll at the shift's end): one draw per accepted Economy
    /// traveller, in queue order. The day's own stream, apart from every
    /// traveller's, so a stranding never shifts who travels, who lies or what
    /// they carry.
    /// </summary>
    public static int ForStrandings(int daySeed) => Mix(daySeed, StrandingSalt);

    /// <summary>Salt for the day's stranding-fate stream ("FATE").</summary>
    public const int StrandingFateSalt = 0x46415445;

    /// <summary>
    /// Seed for the day's stranding fates (the endings and strandings spec
    /// §6.1; StrandingFates.Pick and Line): two values per stranded traveller,
    /// in queue order, after the roll. Apart from the stranding stream, so who
    /// is stranded never moves, and from every traveller's.
    /// </summary>
    public static int ForStrandingFates(int daySeed) => Mix(daySeed, StrandingFateSalt);

    /// <summary>Salt for a traveller's waiver-signing stream ("SIGN").</summary>
    public const int WaiverSignSalt = 0x5349474E;

    /// <summary>
    /// Seed for one traveller's answer to the desk's waiver pad (the endings
    /// and strandings spec §7.3; Waivers.PadReply): one draw against their
    /// personality's refusal chance. Its own stream, so offering the pad never
    /// moves who travels, who lies or what they carry.
    /// </summary>
    public static int ForWaiverSign(int caseSeed) => Mix(caseSeed, WaiverSignSalt);

    /// <summary>Salt for a traveller's forgetting stream ("FRGT").</summary>
    public const int ForgetSalt = 0x46524754;

    /// <summary>
    /// Seed for whether one traveller forgets their forgettable papers (the
    /// Entry Ticket; DocumentHandOvers.Forgets): one draw against their
    /// personality's forgetPaper chance. Its own stream, so forgetting never
    /// moves who travels, who lies or what they carry.
    /// </summary>
    public static int ForForgetting(int caseSeed) => Mix(caseSeed, ForgetSalt);

    /// <summary>Salt for a liar's slip stream ("SLIP").</summary>
    public const int SlipSalt = 0x534C4950;

    /// <summary>
    /// Seed for one liar's slip roll (the personalities spec's T9): one draw
    /// against the day's slipChance, after the lie is planned; apart from every
    /// other stream, so a slip never moves who travels, who lies or what they
    /// carry, and nothing but the slip reads it.
    /// </summary>
    public static int ForSlip(int caseSeed) => Mix(caseSeed, SlipSalt);

    /// <summary>Salt for a traveller's personality stream ("PRSN").</summary>
    public const int PersonalitySalt = 0x5052534E;

    /// <summary>
    /// Seed for one generated traveller's personality (the personalities spec's
    /// PS2: one weighted draw over the cast, Personalities.Pick; a premade
    /// draws nothing). Its own stream, which nothing else draws on and whose
    /// draw reads nothing else, so the personality is independent of the kind,
    /// every lie and every fault, and moves no other draw (T1).
    /// </summary>
    public static int ForPersonality(int caseSeed) => Mix(caseSeed, PersonalitySalt);

    /// <summary>Salt for the night's recovery rolls at Home ("RCVR").</summary>
    public const int RecoverySalt = 0x52435652;

    /// <summary>
    /// Seed for the night's recovery rolls at Home (HomeRules.Recovers: one
    /// seed per member, mixed from this one; the Home upgrades spec HU7),
    /// apart from the family's drift and every other stream, so the house's
    /// mood never moves who worsens.
    /// </summary>
    public static int ForRecovery(int daySeed) => Mix(daySeed, RecoverySalt);

    /// <summary>Salt for the night's break-in roll at Home ("BRKN").</summary>
    public const int BreakInSalt = 0x42524B4E;

    /// <summary>
    /// Seed for the night's break-in roll at Home (HomeRules.BreakIn; the Home
    /// upgrades spec HU6), apart from every other stream, so a lock bought
    /// never moves the family's rolls or the slot machine's spins.
    /// </summary>
    public static int ForBreakIns(int daySeed) => Mix(daySeed, BreakInSalt);

    /// <summary>Salt for a traveller's return stream ("BACK").</summary>
    public const int ReturnSalt = 0x4241434B;

    /// <summary>
    /// Seed for whether and how a denied traveller comes back (wave 5, lesson
    /// 9; Returns.Plan: the chance, then the story), drawn when the clerk
    /// denies them. Its own stream, which nothing else draws on, so a return
    /// moves no other draw of the traveller.
    /// </summary>
    public static int ForReturn(int caseSeed) => Mix(caseSeed, ReturnSalt);

    /// <summary>Salt for a traveller's hidden-layer stream ("HIDN"; the desk machines spec §3).</summary>
    public const int HiddenSalt = 0x4849444E;

    /// <summary>
    /// A traveller's hidden-layer stream (the desk machines spec §3): the
    /// ghosts a forged box leaves under UV and a hidden lie's values
    /// (HiddenLayers, HiddenLies) draw here, apart from the lie and fault
    /// streams, so a case's printed papers never move with them.
    /// </summary>
    public static int ForHidden(int caseSeed) => Mix(caseSeed, HiddenSalt);

    /// <summary>Salt for the day's Diplomatic Contacts ("CNTC"; the desk machines spec §10).</summary>
    public const int ContactSalt = 0x434E5443;

    /// <summary>
    /// The day's Diplomatic Contacts stream (ContactCards.ForDay: which of
    /// today's travellers a tip names, which tip leads the Rolodex), apart
    /// from every traveller's and the day's other streams, so no traveller
    /// moves with it.
    /// </summary>
    public static int ForContacts(int daySeed) => Mix(daySeed, ContactSalt);

    /// <summary>Salt for the day's returning travellers' slots ("RSLT").</summary>
    public const int ReturnSlotSalt = 0x52534C54;

    /// <summary>
    /// Seed for the slots the day's returning travellers stand in (wave 5,
    /// lesson 9; Returns.Slots), drawn after the day's violators are placed,
    /// apart from every other stream, so a day with no returning traveller
    /// draws exactly as before.
    /// </summary>
    public static int ForReturnSlots(int daySeed) => Mix(daySeed, ReturnSlotSalt);

    /// <summary>Salt for the slots of the new lies' sure carriers ("CARR").</summary>
    public const int CarrierSalt = 0x43415252;

    /// <summary>Seed for the slots of a day's new lies' sure carriers (LieCarriers.Plan), drawn after the violators and apart from every other stream, so a day with no new lie draws as before.</summary>
    public static int ForCarriers(int daySeed) => Mix(daySeed, CarrierSalt);

    /// <summary>Salt for the day's famous draw ("FAMS").</summary>
    public const int FamousSalt = 0x46414D53;

    /// <summary>
    /// Seed for the day's famous draw (FamousDraw.Pick and the slots the
    /// drawn travellers stand in), one per run and day, apart from every
    /// other stream, so a day with no draw (famousPerDay 0) draws as before.
    /// </summary>
    public static int ForFamous(int daySeed) => Mix(daySeed, FamousSalt);

    /// <summary>Salt for the hall's slot picks ("HALL").</summary>
    public const int HallSlotSalt = 0x48414C4C;

    /// <summary>
    /// Seed for the pick among a hall slot variant's alternatives (HallSlotPick:
    /// "one of N" banners for the same culture): one per run and per
    /// <paramref name="key"/> (the slot's id and the variant's, "13-flag-left-cloth/egypt"),
    /// so runs differ but a replay of the run shows the same hall, a variant's
    /// pick never moves another's, and no traveller's draw is touched.
    /// </summary>
    public static int ForHallSlot(int runSeed, string key) => Mix(Mix(runSeed, HallSlotSalt), OfKey(key));

    /// <summary>Salt for a traveller's citizen file ("LORE").</summary>
    public const int LoreSalt = 0x4C4F5245;

    /// <summary>
    /// Seed for one traveller's citizen file (the scanner app spec §3;
    /// CitizenFile.Lines: which templates, which clue, the drawn years and
    /// kin): every draw a value of it, seeded by the traveller's first visit
    /// (a returning traveller's file comes back the same and grows), apart
    /// from every other stream, so the file never moves who travels, who lies
    /// or what they carry.
    /// </summary>
    public static int ForLore(int caseSeed) => Mix(caseSeed, LoreSalt);

    /// <summary>Where <see cref="OfKey"/> starts ("KEYS"): the value of an empty key.</summary>
    public const int KeyStart = 0x4B455953;

    /// <summary>
    /// A slot key's value ("claim", "answer:q_currency"; VoiceKeys): <see cref="Mix"/>
    /// folded over the key's characters from <see cref="KeyStart"/>, the same in
    /// every runtime (string.GetHashCode is not). A line's pick is a value of
    /// the dialog seed and this (the personalities spec's V4), never a draw, so
    /// a line added to one slot never moves another slot's pick.
    /// </summary>
    public static int OfKey(string key)
    {
        int value = KeyStart;
        if (key != null)
            foreach (char c in key)
                value = Mix(value, c);
        return value;
    }

    /// <summary>Salt for the day's weather ("WTHR").</summary>
    public const int WeatherSalt = 0x57544852;

    /// <summary>Seed for the day's weather (CityWeather.Rains), one per run and day, apart from every other stream.</summary>
    public static int ForWeather(int daySeed) => Mix(daySeed, WeatherSalt);
}
