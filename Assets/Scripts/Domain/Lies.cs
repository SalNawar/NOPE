using System.Collections.Generic;

/// <summary>One of today's places as the lie rules see it: its ids, birth years and whether its dress can leak.</summary>
public readonly struct HomeCandidate
{
    /// <summary>Nation id of the place (matches NationSO.id).</summary>
    public readonly string NationId;

    /// <summary>Era id of the place (matches EraSO.id).</summary>
    public readonly string EraId;

    /// <summary>Earliest birth year of a traveller from here (negative = BCE; 0..0 = none authored, BirthDates.HasYears).</summary>
    public readonly int BirthYearMin;

    /// <summary>Latest birth year of a traveller from here (negative = BCE).</summary>
    public readonly int BirthYearMax;

    /// <summary>This place's signature garment can leak onto the traveller's claimed look (Looks.CanLeak).</summary>
    public readonly bool AppearanceLeakable;

    /// <summary>Creates a candidate.</summary>
    public HomeCandidate(string nationId, string eraId, int birthYearMin, int birthYearMax, bool appearanceLeakable = false)
    {
        NationId = nationId;
        EraId = eraId;
        BirthYearMin = birthYearMin;
        BirthYearMax = birthYearMax;
        AppearanceLeakable = appearanceLeakable;
    }
}

/// <summary>What one traveller's lie plan decided.</summary>
public enum LieOutcome
{
    /// <summary>The traveller is honest (no plan was drawn).</summary>
    Honest,

    /// <summary>The traveller comes from another of today's places; their papers, answers or dress leak tells.</summary>
    Liar,

    /// <summary>The roll said liar, but no tell could show (no other place today could give one; no field of the lie's forms could be forged); the traveller stays honest.</summary>
    NoPossibleLie,

    /// <summary>The traveller is who they say, from where they say, but their papers forge record fields their own record disproves (RecordLies).</summary>
    Forger
}

/// <summary>Where a liar's tell shows; serialized in DayPlanSO, append only.</summary>
public enum TellChannel
{
    /// <summary>Every paper field of the tell's category shows the true home's value.</summary>
    Papers,

    /// <summary>The spoken answer to the category's question gives the true home's value; the papers show the cover.</summary>
    Answer,

    /// <summary>The liar's dress: a dress tell is the true home's signature garment, worn over the claimed look.</summary>
    Appearance
}

/// <summary>One record tell (RecordLies): the forged value of one category on one paper, by the paper's index in the case.</summary>
public readonly struct RecordTell
{
    /// <summary>The paper, by its index in the case.</summary>
    public readonly int Document;

    /// <summary>The forged category.</summary>
    public readonly ClueCategory Category;

    /// <summary>The false value printed.</summary>
    public readonly string Value;

    /// <summary>Creates a record tell.</summary>
    public RecordTell(int document, ClueCategory category, string value)
    {
        Document = document;
        Category = category;
        Value = value;
    }
}

/// <summary>
/// The outcome of one traveller's lie plan: the true home and the tells the
/// liar leaks, on the papers, in speech or in dress (a place lie, Lies.Plan),
/// or the record tells a forger prints (a record lie, RecordLies.Plan).
/// </summary>
public sealed class LiePlan
{
    /// <summary>Shared empty tell list.</summary>
    private static readonly ClueCategory[] NoTells = new ClueCategory[0];

    /// <summary>Shared empty record tell list.</summary>
    private static readonly RecordTell[] NoRecordTells = new RecordTell[0];

    /// <summary>The value of each tell category, printed or spoken (the home's fact, or the tell birth date).</summary>
    private readonly Dictionary<ClueCategory, string> _values;

    /// <summary>The channel each tell category leaks on.</summary>
    private readonly Dictionary<ClueCategory, TellChannel> _channels;

    /// <summary>Creates a place-lie plan (Lies.Plan only).</summary>
    internal LiePlan(LieOutcome outcome, LieKind kind, int homeIndex, IReadOnlyList<ClueCategory> tells,
                     Dictionary<ClueCategory, string> values, Dictionary<ClueCategory, TellChannel> channels)
        : this(outcome, kind, homeIndex, tells, values, channels, NoRecordTells)
    {
    }

    /// <summary>Creates a record-lie plan (RecordLies.Plan only).</summary>
    internal LiePlan(LieOutcome outcome, LieKind kind, IReadOnlyList<RecordTell> recordTells)
        : this(outcome, kind, -1, NoTells, new Dictionary<ClueCategory, string>(), new Dictionary<ClueCategory, TellChannel>(), recordTells)
    {
    }

    private LiePlan(LieOutcome outcome, LieKind kind, int homeIndex, IReadOnlyList<ClueCategory> tells,
                    Dictionary<ClueCategory, string> values, Dictionary<ClueCategory, TellChannel> channels, IReadOnlyList<RecordTell> recordTells)
    {
        Outcome = outcome;
        Kind = kind;
        HomeIndex = homeIndex;
        Tells = tells;
        _values = values;
        _channels = channels;
        RecordTells = recordTells;
    }

    /// <summary>A plan with no home and no tells.</summary>
    internal static LiePlan Without(LieOutcome outcome, LieKind kind) =>
        new LiePlan(outcome, kind, -1, NoTells, new Dictionary<ClueCategory, string>(), new Dictionary<ClueCategory, TellChannel>());

    /// <summary>What the plan decided.</summary>
    public LieOutcome Outcome { get; }

    /// <summary>The lie planned (Lies.Roll's pick).</summary>
    public LieKind Kind { get; }

    /// <summary>Index of the true home in the (unfiltered) list Lies.Plan was given; -1 unless <see cref="LieOutcome.Liar"/>.</summary>
    public int HomeIndex { get; }

    /// <summary>The place-tell categories, in pick order; empty unless <see cref="LieOutcome.Liar"/>.</summary>
    public IReadOnlyList<ClueCategory> Tells { get; }

    /// <summary>The record tells, in the lie's fixed order; empty unless <see cref="LieOutcome.Forger"/>.</summary>
    public IReadOnlyList<RecordTell> RecordTells { get; }

    /// <summary>The channel a place-tell category leaks on, or null when the category is not a tell.</summary>
    public TellChannel? ChannelOf(ClueCategory category) =>
        _channels.TryGetValue(category, out TellChannel channel) ? channel : (TellChannel?)null;

    /// <summary>A place tell's value (the true home's fact, or the tell birth date), or null when the category is not a tell.</summary>
    public string TellValue(ClueCategory category) =>
        _values.TryGetValue(category, out string value) ? value : null;

    /// <summary>
    /// Rewrites the tells into the papers and flags each rewritten field as a
    /// tell: a Papers place tell rewrites every field of its category on every
    /// paper; a record tell rewrites the fields of its category on its own
    /// paper only (a borrowed manifest rewrites that form, not every Citizen
    /// ID), keeping the value it covers (DocumentField.erased: what the chip
    /// still holds, the desk machines spec §3). An Answer or Appearance tell
    /// leaves the papers on the cover.
    /// Changes nothing for an Honest or NoPossibleLie plan. Null papers and
    /// fields are skipped.
    /// </summary>
    public void ApplyTo(IReadOnlyList<IReadOnlyList<DocumentField>> documents)
    {
        if (documents == null)
            return;

        for (int d = 0; d < documents.Count; d++)
        {
            IReadOnlyList<DocumentField> paper = documents[d];
            if (paper == null)
                continue;

            foreach (DocumentField field in paper)
            {
                if (field == null)
                    continue;

                if (ChannelOf(field.category) == TellChannel.Papers)
                {
                    field.value = _values[field.category];
                    field.isAnachronism = true;
                }

                foreach (RecordTell tell in RecordTells)
                {
                    if (tell.Document == d && tell.Category == field.category)
                    {
                        if (string.IsNullOrEmpty(field.erased))
                            field.erased = field.value ?? string.Empty;
                        field.value = tell.Value;
                        field.isAnachronism = true;
                    }
                }
            }
        }
    }
}

/// <summary>
/// Who lies, which lie, and for a place lie where they really come from and
/// which tells they leak on their papers, in their answers or in their dress.
/// Pure and seeded, so every rule and the draw order are tested headless.
/// Draws on the traveller's lie stream (Seeds.ForLies), in this order:
/// <see cref="Roll"/> (the roll, then the kind when two or more lies are
/// enabled for this traveller today); then the planner: for a place lie
/// (<see cref="Plan"/>: a false origin among today's other places, or
/// smuggling from the present in <see cref="SmuggledCategories"/>) the home,
/// one pick per tell (a category/channel option), the paper or dress partner of an all-spoken plan, then the birth year when
/// BirthDate is a tell on either channel; for a record lie RecordLies.Plan
/// (the variant, then each forged value).
/// </summary>
public static class Lies
{
    /// <summary>One way a home can leak a category: on the papers, in an answer or in dress.</summary>
    private readonly struct TellOption
    {
        /// <summary>The leaked category.</summary>
        public readonly ClueCategory Category;

        /// <summary>Where it leaks.</summary>
        public readonly TellChannel Channel;

        /// <summary>Creates an option.</summary>
        public TellOption(ClueCategory category, TellChannel channel)
        {
            Category = category;
            Channel = channel;
        }
    }

    /// <summary>The categories a smuggler's tells come from (traveller types L1, L6): the currency carried and the technology declared, never a place's tongue, capital, ruler or dress.</summary>
    public static readonly ClueCategory[] SmuggledCategories = { ClueCategory.Currency, ClueCategory.Technology };

    /// <summary>
    /// Whether a traveller may lie at all: not an honest premade (premades are
    /// honest unless authored as liars), no planned fault (a closure's
    /// violator or a guaranteed procedure's breaker: one fault source, K5), and
    /// papers to leak tells on. Exempt travellers make no draw.
    /// </summary>
    public static bool MayLie(bool honestPremade, bool noPlannedFault, bool hasPapers) =>
        !honestPremade && noPlannedFault && hasPapers;

    /// <summary>
    /// Rolls one traveller's lie (traveller types K5, §6.2): with probability
    /// <paramref name="liarChance"/> the traveller lies (one Value draw), and
    /// the lie is one of <paramref name="lieKinds"/> (the lies enabled today
    /// that fit the traveller's kind, in the plan's order: LieKinds.For),
    /// picked uniformly with one Range draw when two or more are enabled, so
    /// a one-lie day draws as before. Null: honest. No lie enabled, or a null
    /// <paramref name="rng"/>: honest with no draw.
    /// </summary>
    public static LieKind? Roll(float liarChance, IReadOnlyList<LieKind> lieKinds, IRandomSource rng)
    {
        if (rng == null || lieKinds == null || lieKinds.Count == 0)
            return null;

        if (!(rng.Value() < liarChance))
            return null;

        return lieKinds.Count == 1 ? lieKinds[0] : lieKinds[rng.Range(0, lieKinds.Count)];
    }

    /// <summary>
    /// Plans a rolled place lie: a false origin among <paramref name="todays"/>
    /// (L7), or, with the present as the one candidate, the fake displaced
    /// (L8; <paramref name="kind"/> names which, and the plan carries it). A
    /// (category, channel) option of a candidate place is open when <paramref name="channels"/>
    /// allows the channel and Forgery.IsProvableTell holds: Papers for a
    /// category the papers print (first-appearance order), then Answer for
    /// one of <paramref name="answerTellCategories"/> (today's question
    /// categories that may carry an Answer tell, in question order;
    /// InterviewDay.AnswerTellCategories), then Appearance for Culture
    /// (Looks.EvidenceCategory) when the place's
    /// HomeCandidate.AppearanceLeakable holds.
    /// The true home is picked uniformly among the places with at least one
    /// open option, and max(1, min(<paramref name="tellCount"/>, the distinct
    /// categories among the home's options)) tells are picked one uniform
    /// draw each over the options still open; a pick closes the other option
    /// of its category, so a category leaks on one channel only. An answer only
    /// hints (Saleh, 2026-09-26): when the papers or the dress are open channels
    /// a home with no paper or dress option is no candidate, and a liar whose
    /// tells are all spoken gets one more draw, a paper or dress partner (so a
    /// liar can always be proved; the plan may then hold one tell more than
    /// <paramref name="tellCount"/>). A liar for
    /// whom no place qualifies is NoPossibleLie. A null <paramref name="rng"/>
    /// is Honest with no draw; a null list counts as empty.
    /// <paramref name="filter"/> (traveller types L1, L6) keeps only those
    /// categories' options, the dress option included only when it holds
    /// Culture; null keeps every option. The plan carries
    /// <paramref name="kind"/> (a false origin, or smuggling: the present as
    /// the only candidate and <see cref="SmuggledCategories"/>).
    /// </summary>
    public static LiePlan Plan(int tellCount,
                               string claimNationId, string claimEraId, string coverBirthDate,
                               IReadOnlyList<HomeCandidate> todays, IReadOnlyList<DocumentField> papers,
                               IReadOnlyList<ClueCategory> answerTellCategories, IReadOnlyList<TellChannel> channels,
                               FactTable facts, ICollection<ClueCategory> bookCategories, IRandomSource rng,
                               LieKind kind = LieKind.FalseOrigin, ICollection<ClueCategory> filter = null)
    {
        if (rng == null)
            return LiePlan.Without(LieOutcome.Honest, kind);

        bool papersOpen = Allows(channels, TellChannel.Papers);
        bool answersOpen = Allows(channels, TellChannel.Answer);
        bool dressOpen = Allows(channels, TellChannel.Appearance) && (filter == null || filter.Contains(Looks.EvidenceCategory));
        List<ClueCategory> printed = papersOpen ? Keep(PrintedCategories(papers), filter) : new List<ClueCategory>();
        List<ClueCategory> asked = answersOpen ? Keep(Distinct(answerTellCategories), filter) : new List<ClueCategory>();

        bool provable = papersOpen || dressOpen;
        var candidates = new List<int>();
        var optionsByCandidate = new List<List<TellOption>>();

        if (todays != null)
        {
            for (int i = 0; i < todays.Count; i++)
            {
                HomeCandidate place = todays[i];
                if (place.NationId == claimNationId && place.EraId == claimEraId)
                    continue;

                var options = new List<TellOption>();
                foreach (ClueCategory category in printed)
                    if (Forgery.IsProvableTell(category, claimNationId, claimEraId, coverBirthDate, place, facts, bookCategories))
                        options.Add(new TellOption(category, TellChannel.Papers));
                foreach (ClueCategory category in asked)
                    if (Forgery.IsProvableTell(category, claimNationId, claimEraId, coverBirthDate, place, facts, bookCategories))
                        options.Add(new TellOption(category, TellChannel.Answer));
                if (dressOpen && place.AppearanceLeakable &&
                    Forgery.IsProvableTell(Looks.EvidenceCategory, claimNationId, claimEraId, coverBirthDate, place, facts, bookCategories))
                    options.Add(new TellOption(Looks.EvidenceCategory, TellChannel.Appearance));

                // An answer only hints (Saleh, 2026-09-26): with a paper or dress channel open, a home that could leak only on answers cannot be proved, so it is no candidate.
                if (options.Count > 0 && (!provable || options.Exists(o => o.Channel != TellChannel.Answer)))
                {
                    candidates.Add(i);
                    optionsByCandidate.Add(options);
                }
            }
        }

        if (candidates.Count == 0)
            return LiePlan.Without(LieOutcome.NoPossibleLie, kind);

        int pick = rng.Range(0, candidates.Count);
        int homeIndex = candidates[pick];
        HomeCandidate home = todays[homeIndex];
        List<TellOption> pool = optionsByCandidate[pick];

        int categories = CategoryCount(pool);
        int count = tellCount < 1 ? 1 : tellCount > categories ? categories : tellCount;
        var all = new List<TellOption>(pool);
        var tells = new List<ClueCategory>(count);
        var channelOf = new Dictionary<ClueCategory, TellChannel>();
        for (int k = 0; k < count; k++)
        {
            TellOption option = pool[rng.Range(0, pool.Count)];
            tells.Add(option.Category);
            channelOf[option.Category] = option.Channel;
            pool.RemoveAll(o => o.Category == option.Category);
        }

        // A spoken tell alone proves nothing (answers only hint): it gets one provable partner, a paper or dress tell (one extra draw; a partner of the same category moves that tell to its paper).
        if (provable && !tells.Exists(c => channelOf[c] != TellChannel.Answer))
        {
            List<TellOption> partners = all.FindAll(o => o.Channel != TellChannel.Answer);
            TellOption partner = partners[rng.Range(0, partners.Count)];
            if (!tells.Contains(partner.Category))
                tells.Add(partner.Category);
            channelOf[partner.Category] = partner.Channel;
        }

        var values = new Dictionary<ClueCategory, string>();
        foreach (ClueCategory category in tells)
            if (category != ClueCategory.BirthDate)
                values[category] = facts.Get(home.NationId, home.EraId, category);

        if (tells.Contains(ClueCategory.BirthDate))
            values[ClueCategory.BirthDate] = BirthDates.PickOtherYear(coverBirthDate, home.BirthYearMin, home.BirthYearMax, rng);

        return new LiePlan(LieOutcome.Liar, kind, homeIndex, tells.AsReadOnly(), values, channelOf);
    }

    /// <summary>The categories of <paramref name="list"/> that <paramref name="filter"/> holds, in order (every one for a null filter).</summary>
    private static List<ClueCategory> Keep(List<ClueCategory> list, ICollection<ClueCategory> filter)
    {
        if (filter == null)
            return list;

        list.RemoveAll(c => !filter.Contains(c));
        return list;
    }

    /// <summary>True when the channel list holds the channel (a null list holds none).</summary>
    private static bool Allows(IReadOnlyList<TellChannel> channels, TellChannel channel)
    {
        if (channels == null)
            return false;

        foreach (TellChannel c in channels)
            if (c == channel)
                return true;

        return false;
    }

    /// <summary>The distinct categories of a list, in order (empty for null).</summary>
    private static List<ClueCategory> Distinct(IReadOnlyList<ClueCategory> categories)
    {
        var distinct = new List<ClueCategory>();
        if (categories == null)
            return distinct;

        foreach (ClueCategory category in categories)
            if (!distinct.Contains(category))
                distinct.Add(category);

        return distinct;
    }

    /// <summary>How many distinct categories the options cover.</summary>
    private static int CategoryCount(List<TellOption> options)
    {
        var seen = new List<ClueCategory>();
        foreach (TellOption option in options)
            if (!seen.Contains(option.Category))
                seen.Add(option.Category);
        return seen.Count;
    }

    /// <summary>The distinct categories the papers print, in first-appearance order.</summary>
    private static List<ClueCategory> PrintedCategories(IReadOnlyList<DocumentField> papers)
    {
        var printed = new List<ClueCategory>();
        if (papers == null)
            return printed;

        foreach (DocumentField field in papers)
            if (field != null && !printed.Contains(field.category))
                printed.Add(field.category);

        return printed;
    }
}
