using System.Collections.Generic;

/// <summary>Which kind of row a compare selection came from.</summary>
public enum EvidenceKind
{
    /// <summary>No typed evidence (plain visual compare).</summary>
    None,

    /// <summary>A field on one of the visitor's documents.</summary>
    DocumentField,

    /// <summary>A reference-book truth entry.</summary>
    ReferenceEntry,

    /// <summary>A field from the agency's citizen records.</summary>
    RecordField,

    /// <summary>A traveller's spoken answer in the interview transcript.</summary>
    Answer,

    /// <summary>A garment the traveller wears (the traveller wheel's look menu).</summary>
    Appearance,

    /// <summary>The traveller at the desk as seen (the Look menu's face; the document design spec, D8): the truth a paper's photo is held against.</summary>
    Person,

    /// <summary>What a desk machine reads on one of the traveller's papers (the desk machines spec §1): a line of its chip (the chip reader) or a mark under UV (the torch): the truth that paper's own print is held against.</summary>
    Hidden
}

/// <summary>How a discrepancy was proved.</summary>
public enum DiscrepancyProof
{
    /// <summary>The statement (papers, answer or worn garment) differs from the claimed place's reference entry.</summary>
    ClaimMismatch,

    /// <summary>The statement matches a reference entry that belongs to a different origin.</summary>
    ForeignOrigin,

    /// <summary>The statement differs from the agency's citizen record.</summary>
    RecordMismatch,

    /// <summary>
    /// Two of the traveller's papers disagree on one compared category
    /// (PaperChecks; redesign phase 7, traveller types L4): one of them is
    /// forged, and the report names neither.
    /// </summary>
    CrossMismatch,

    /// <summary>A paper's photo shows someone other than the traveller at the desk (the document design spec, D8): a statement against the person.</summary>
    PersonMismatch,

    /// <summary>A paper's print differs from what a desk machine reads on that same paper (the desk machines spec §1-3): its chip holds another value, or under UV a ghost or a missing microprint shows.</summary>
    HiddenMismatch
}

/// <summary>
/// Typed metadata carried by one side of a comparison so the discrepancy
/// system can tell a real contradiction from a meaningless mismatch.
/// Pure data: identified by string ids so the domain stays decoupled from
/// ScriptableObjects and scenes.
/// </summary>
public struct CompareEvidence
{
    /// <summary>What kind of row this evidence came from.</summary>
    public EvidenceKind kind;

    /// <summary>Clue category of the field / book.</summary>
    public ClueCategory category;

    /// <summary>The canonical value (never display text: see DisplayText).</summary>
    public string value;

    /// <summary>Statement side (document field, answer or garment): true if the value is a liar's tell.</summary>
    public bool isAnachronism;

    /// <summary>Reference side: nation id the entry applies to (null/empty = any).</summary>
    public string entryNationId;

    /// <summary>Reference side: era id the entry applies to.</summary>
    public string entryEraId;

    /// <summary>Reference side: display label for the entry's origin ("Latia, Ancient Rome"); never blank for a book row (FactTable.Add refuses one, audit R1-017), so a proof names the place as it is (audit R1-010: no English fallback in Domain).</summary>
    public string entryOriginLabel;

    /// <summary>Record side: the full name of the person the citizen record belongs to (Prove takes only the traveller's own).</summary>
    public string recordOwner;

    /// <summary>Document side: the paper the field is on, by its index in the case (EvidencePicks.ForField; -1 when unknown, 0 when unset). Two fields of one paper never cross-prove.</summary>
    public int document;

    /// <summary>A seal's office (the document design spec, D4): a paper's seal names the office that issues its form (DocumentField.issuer), a Seal Register row the office it pictures; blank for everything else.</summary>
    public string issuer;

    /// <summary>Answer side: the clerk heard it untranslated (the traveller's tongue foreign today and its Speech translator not owned; Saleh 2026-10-17), so what it says is not understood: it proves nothing and matches nothing (FindingKind.NotUnderstood).</summary>
    public bool notUnderstood;

    /// <summary>Evidence for a clicked document-field row of paper <paramref name="document"/> (its index in the case; -1 when unknown).</summary>
    public static CompareEvidence FromDocumentField(DocumentField field, int document) => new CompareEvidence
    {
        kind = EvidenceKind.DocumentField,
        category = field.category,
        value = field.value,
        isAnachronism = field.isAnachronism,
        document = document,
        issuer = field.issuer
    };

    /// <summary>Evidence for a clicked reference-book entry row.</summary>
    public static CompareEvidence ForReferenceEntry(ClueCategory bookCategory, string value, string nationId, string eraId, string originLabel) => new CompareEvidence
    {
        kind = EvidenceKind.ReferenceEntry,
        category = bookCategory,
        value = value,
        entryNationId = nationId,
        entryEraId = eraId,
        entryOriginLabel = originLabel
    };

    /// <summary>Evidence for a Seal Register row: <paramref name="office"/>'s true seal (its description, Seals.Describe), a truth source named <paramref name="officeName"/>.</summary>
    public static CompareEvidence ForSealRow(string value, string office, string officeName) => new CompareEvidence
    {
        kind = EvidenceKind.ReferenceEntry,
        category = ClueCategory.Seal,
        value = value,
        issuer = office,
        entryOriginLabel = officeName
    };

    /// <summary>Evidence for the traveller at the desk as seen: who they are (Looks.IdentityKey), the truth a photo is held against.</summary>
    public static CompareEvidence ForPerson(string identity) => new CompareEvidence
    {
        kind = EvidenceKind.Person,
        category = ClueCategory.Photo,
        value = identity
    };

    /// <summary>Evidence for what a desk machine reads on paper <paramref name="document"/> (the desk machines spec §1): a chip line or a UV mark of <paramref name="category"/> reading <paramref name="value"/>, a fault when the machine marks one (<paramref name="fault"/>: a chip line that differs from the print, a ghost, a missing microprint).</summary>
    public static CompareEvidence ForHidden(ClueCategory category, string value, int document, bool fault) => new CompareEvidence
    {
        kind = EvidenceKind.Hidden,
        category = category,
        value = value ?? string.Empty,
        isAnachronism = fault,
        document = document
    };

    /// <summary>Evidence for a clicked field of <paramref name="owner"/>'s citizen record.</summary>
    public static CompareEvidence ForRecordField(ClueCategory category, string value, string owner) => new CompareEvidence
    {
        kind = EvidenceKind.RecordField,
        category = category,
        value = value,
        recordOwner = owner
    };

    /// <summary>Evidence for a clicked interview answer row: the canonical value the traveller said, a tell when <paramref name="isTell"/>; not <paramref name="understood"/> when the clerk heard it untranslated (it then proves and matches nothing).</summary>
    public static CompareEvidence ForAnswer(ClueCategory category, string value, bool isTell, bool understood = true) => new CompareEvidence
    {
        kind = EvidenceKind.Answer,
        category = category,
        value = value,
        isAnachronism = isTell,
        notUnderstood = !understood
    };

    /// <summary>Evidence for a garment the player looked at: its source place's Culture value, a tell when <paramref name="isTell"/>.</summary>
    public static CompareEvidence ForAppearance(ClueCategory category, string value, bool isTell) => new CompareEvidence
    {
        kind = EvidenceKind.Appearance,
        category = category,
        value = value,
        isAnachronism = isTell
    };

    /// <summary>
    /// The value a comparison matches on: this side's typed evidence value
    /// when it carries evidence (a garment shows its item name but matches on
    /// its place's Culture value), else the text shown. Caller: ComparePair.Matches.
    /// </summary>
    public string MatchValue(string shown) => kind != EvidenceKind.None ? value : shown;
}

/// <summary>One documented contradiction on the current case.</summary>
public sealed class Discrepancy
{
    /// <summary>Category that was disproved (Language, Currency, ...).</summary>
    public ClueCategory category;

    /// <summary>The tell's value, as printed or as spoken.</summary>
    public string documentValue;

    /// <summary>
    /// Mismatch proof: the historically consistent value for the claim per the
    /// reference book. Null when this discrepancy was proved by origin match.
    /// </summary>
    public string expectedValue;

    /// <summary>
    /// Match proof: where the printed or spoken value actually belongs (a
    /// different nation/era than claimed). Null when proved by mismatch.
    /// </summary>
    public string actualOrigin;

    /// <summary>How this contradiction was proved.</summary>
    public DiscrepancyProof provedBy;

    /// <summary>Where the tell was stated: DocumentField (papers), Answer (the traveller said it) or Appearance (the traveller wears it).</summary>
    public EvidenceKind source;

    /// <summary>The paper the stated value is printed on, by its index in the case (a DocumentField statement; the first paper of a cross proof); -1 for a spoken or worn statement. Added for the wheel's question about a logged difference (Confrontations), which names the paper; nothing in the proof reads it.</summary>
    public int statementDocument = -1;

    /// <summary>A cross proof's other paper, by its index in the case; -1 for every other proof. Read only by the wheel's question (Confrontations).</summary>
    public int otherDocument = -1;

    /// <summary>The UI string key of this deviation's report line (ReportKeyFor).</summary>
    public string ReportKey => ReportKeyFor(provedBy, source);

    /// <summary>The value the statement is held against: the expected or recorded value, the other paper's value (a cross proof), or the place the stated value belongs to.</summary>
    public string ReportOther => provedBy == DiscrepancyProof.ForeignOrigin ? actualOrigin : expectedValue;

    /// <summary>
    /// The UI string key of a deviation line: "deviation." + claimMismatch /
    /// foreignOrigin / recordMismatch + "." + said (an answer), worn (a garment
    /// the traveller wears) or papers (any other statement); a cross proof is
    /// always two papers, so "deviation.crossMismatch.papers" whatever the
    /// statement kind; a photo against the person is always a paper's,
    /// "deviation.personMismatch.papers". The English templates live in world_source.json
    /// ui.strings ({0} = the category word, {1} = the stated value, {2} = ReportOther).
    /// </summary>
    public static string ReportKeyFor(DiscrepancyProof proof, EvidenceKind statement)
    {
        string how = proof == DiscrepancyProof.HiddenMismatch ? "hiddenMismatch"
                   : proof == DiscrepancyProof.ForeignOrigin ? "foreignOrigin"
                   : proof == DiscrepancyProof.RecordMismatch ? "recordMismatch"
                   : proof == DiscrepancyProof.CrossMismatch ? "crossMismatch"
                   : proof == DiscrepancyProof.PersonMismatch ? "personMismatch"
                   : "claimMismatch";
        string who = proof == DiscrepancyProof.CrossMismatch || proof == DiscrepancyProof.PersonMismatch || proof == DiscrepancyProof.HiddenMismatch ? "papers"
                   : statement == EvidenceKind.Answer ? "said" : statement == EvidenceKind.Appearance ? "worn" : "papers";
        return "deviation." + how + "." + who;
    }

}

/// <summary>
/// Per-case list of documented contradictions (the Deviation Report). Pure C#
/// so the rules are unit-testable. <see cref="Prove"/> decides whether a
/// compared pair is a true contradiction: a statement (document field,
/// answer or worn garment) against one truth source (a reference entry or
/// the citizen record), proved either way:
/// - MISMATCH proof: a liar's tell differs from the reference entry that
///   applies to the CLAIMED nation+era, or from the agency's record.
/// - MATCH proof: a liar's tell equals a reference entry that does
///   NOT apply to the claim: the value provably belongs somewhere else
///   (e.g. papers claim Medieval but the declared device matches Ancient Rome).
/// - CROSS proof: two of the traveller's papers disagree on one compared
///   category and one of them is a tell (PaperChecks; papers prove, answers
///   hint). The report names neither paper as the forgery.
/// <see cref="Add"/> documents it once per category.
/// </summary>
public sealed class DiscrepancyLog
{
    private readonly List<Discrepancy> _items = new();

    /// <summary>The documented categories (one discrepancy each).</summary>
    private readonly HashSet<ClueCategory> _categories = new();

    /// <summary>Registered discrepancies, in registration order.</summary>
    public IReadOnlyList<Discrepancy> Items => _items;

    /// <summary>Number of registered discrepancies.</summary>
    public int Count => _items.Count;

    /// <summary>The documented categories, one discrepancy each: what the Analysis Scanner no longer marks (PaperAnalysis.First).</summary>
    public IReadOnlyCollection<ClueCategory> Categories => _categories;

    /// <summary>Empties the log (call when a new case starts).</summary>
    public void Clear()
    {
        _items.Clear();
        _categories.Clear();
    }

    /// <summary>
    /// Whether a compared pair proves a contradiction of the current claim by
    /// <paramref name="travellerName"/>: the proof, or null when it proves
    /// nothing. Two fields of two different papers prove a cross mismatch
    /// when they contradict (PaperChecks.Contradict) and one is a tell.
    /// Otherwise the statement side (a document field, an answer or a garment)
    /// must be a liar's tell and face exactly one truth source (a reference
    /// entry, or a field of the traveller's own citizen record that holds a
    /// value) of the same category; two spoken or worn statements, an answer
    /// against a paper (a hint, never a proof) or two truths prove nothing.
    /// A seal or a photo (the document design spec, D4, D8) proves only its
    /// own way: SealProof against a Seal Register row, PhotoProof against the
    /// person; never across papers.
    /// Pure: no log changes.
    /// </summary>
    public static Discrepancy Prove(CompareEvidence a, CompareEvidence b, string claimedNationId, string claimedEraId, string travellerName)
    {
        if (a.notUnderstood || b.notUnderstood)
            return null; // an answer heard untranslated says nothing the clerk understood (Saleh 2026-10-17)
        if (a.kind == EvidenceKind.Hidden || b.kind == EvidenceKind.Hidden)
            return HiddenProof(a, b);
        if (a.category == ClueCategory.Seal || b.category == ClueCategory.Seal)
            return SealProof(a, b);
        if (a.category == ClueCategory.Photo || b.category == ClueCategory.Photo)
            return PhotoProof(a, b);

        if (a.kind == EvidenceKind.DocumentField && b.kind == EvidenceKind.DocumentField)
            return CrossProof(a, b);

        CompareEvidence statement, truth;
        if (IsStatement(a.kind))
        {
            statement = a;
            truth = b;
        }
        else
        {
            statement = b;
            truth = a;
        }

        // Must be one statement (papers, answer or garment) against one truth source (book or records).
        if (!IsStatement(statement.kind))
            return null;
        if (truth.kind != EvidenceKind.ReferenceEntry && truth.kind != EvidenceKind.RecordField)
            return null;

        // Same category: comparing Language against Currency proves nothing.
        if (statement.category != truth.category)
            return null;

        // Only a liar's tell is a contradiction; a coincidental
        // mismatch/match on an honest statement proves nothing.
        if (!statement.isAnachronism)
            return null;

        return truth.kind == EvidenceKind.RecordField
            ? RecordProof(statement, truth, travellerName)
            : ReferenceProof(statement, truth, claimedNationId, claimedEraId);
    }

    /// <summary>
    /// Reference proof of a tell against a book row, either way: MISMATCH when
    /// the row applies to the claimed nation and era and differs, MATCH when it
    /// belongs to another origin and equals the tell. Without a claimed era
    /// there is nothing to contradict.
    /// </summary>
    private static Discrepancy ReferenceProof(CompareEvidence statement, CompareEvidence truth, string claimedNationId, string claimedEraId)
    {
        if (string.IsNullOrEmpty(claimedEraId))
            return null;

        bool entryAppliesToClaim = AppliesToClaim(truth, claimedNationId, claimedEraId);

        bool valuesMatch = Values.Match(statement.value, truth.value);

        if (entryAppliesToClaim && !valuesMatch)
        {
            // Mismatch proof: the claim's reference disagrees with the statement.
            return new Discrepancy
            {
                category = statement.category,
                documentValue = statement.value,
                expectedValue = truth.value,
                provedBy = DiscrepancyProof.ClaimMismatch,
                source = statement.kind,
                statementDocument = PaperOf(statement)
            };
        }

        if (!entryAppliesToClaim && valuesMatch)
        {
            // Match proof: the stated value belongs to a different origin.
            return new Discrepancy
            {
                category = statement.category,
                documentValue = statement.value,
                actualOrigin = truth.entryOriginLabel,
                provedBy = DiscrepancyProof.ForeignOrigin,
                source = statement.kind,
                statementDocument = PaperOf(statement)
            };
        }

        return null;
    }

    /// <summary>
    /// Seal proof (the document design spec, D4): a paper's seal that is a
    /// tell against a Seal Register row. MISMATCH when the row is the office
    /// that issues the paper's form (the issuer) and the seals differ; MATCH
    /// when the row is another office's and the seals are the same (the paper
    /// carries that office's seal: its name is where it belongs). Anything
    /// else (two papers, a seal and another category, an honest seal) proves
    /// nothing.
    /// </summary>
    private static Discrepancy SealProof(CompareEvidence a, CompareEvidence b)
    {
        CompareEvidence statement = a.kind == EvidenceKind.DocumentField ? a : b;
        CompareEvidence truth = a.kind == EvidenceKind.DocumentField ? b : a;
        if (statement.kind != EvidenceKind.DocumentField || truth.kind != EvidenceKind.ReferenceEntry ||
            statement.category != ClueCategory.Seal || truth.category != ClueCategory.Seal || !statement.isAnachronism ||
            string.IsNullOrEmpty(statement.issuer) || string.IsNullOrEmpty(truth.issuer))
            return null;

        bool sameOffice = statement.issuer == truth.issuer;
        bool same = Values.Match(statement.value, truth.value);
        if (sameOffice && !same)
            return new Discrepancy
            {
                category = ClueCategory.Seal,
                documentValue = statement.value,
                expectedValue = truth.value,
                provedBy = DiscrepancyProof.ClaimMismatch,
                source = EvidenceKind.DocumentField,
                statementDocument = PaperOf(statement)
            };
        if (!sameOffice && same)
            return new Discrepancy
            {
                category = ClueCategory.Seal,
                documentValue = statement.value,
                actualOrigin = truth.entryOriginLabel,
                provedBy = DiscrepancyProof.ForeignOrigin,
                source = EvidenceKind.DocumentField,
                statementDocument = PaperOf(statement)
            };
        return null;
    }

    /// <summary>
    /// Photo proof (the document design spec, D8): a paper's photo that is a
    /// tell against the traveller at the desk (the Look menu's face) when they
    /// are not the same person. Anything else (two photos, a photo and
    /// another category, an honest photo) proves nothing.
    /// </summary>
    private static Discrepancy PhotoProof(CompareEvidence a, CompareEvidence b)
    {
        CompareEvidence statement = a.kind == EvidenceKind.DocumentField ? a : b;
        CompareEvidence person = a.kind == EvidenceKind.DocumentField ? b : a;
        if (statement.kind != EvidenceKind.DocumentField || person.kind != EvidenceKind.Person ||
            statement.category != ClueCategory.Photo || person.category != ClueCategory.Photo ||
            !statement.isAnachronism || Values.Match(statement.value, person.value))
            return null;

        return new Discrepancy
        {
            category = ClueCategory.Photo,
            documentValue = statement.value,
            expectedValue = person.value,
            provedBy = DiscrepancyProof.PersonMismatch,
            source = EvidenceKind.DocumentField,
            statementDocument = PaperOf(statement)
        };
    }

    /// <summary>
    /// Hidden proof (the desk machines spec §1-3): a paper's printed box
    /// against what a desk machine reads on that same paper and box category
    /// (its chip's line, or a mark under UV), when the machine marks a fault
    /// there and the two differ. The print need not be a tell: a hidden lie's
    /// print is true to the eye. Anything else (another paper, another
    /// category, an honest chip line, two machine readings) proves nothing.
    /// </summary>
    private static Discrepancy HiddenProof(CompareEvidence a, CompareEvidence b)
    {
        CompareEvidence statement = a.kind == EvidenceKind.DocumentField ? a : b;
        CompareEvidence hidden = a.kind == EvidenceKind.Hidden ? a : b;
        if (statement.kind != EvidenceKind.DocumentField || hidden.kind != EvidenceKind.Hidden || statement.category != hidden.category
            || statement.document < 0 || statement.document != hidden.document || !hidden.isAnachronism || Values.Match(statement.value, hidden.value))
            return null;
        return new Discrepancy
        {
            category = statement.category,
            documentValue = statement.value,
            expectedValue = hidden.value,
            provedBy = DiscrepancyProof.HiddenMismatch,
            source = EvidenceKind.DocumentField,
            statementDocument = statement.document
        };
    }

    /// <summary>
    /// True when a reference entry is about the claimed place: its era is the
    /// claimed era and it names the claimed nation or none. The rule of both
    /// reference proofs, and the workbench's "not the claimed place"
    /// (FindingRules.Classify).
    /// </summary>
    public static bool AppliesToClaim(CompareEvidence entry, string claimedNationId, string claimedEraId) =>
        !string.IsNullOrEmpty(entry.entryEraId) && entry.entryEraId == claimedEraId &&
        (string.IsNullOrEmpty(entry.entryNationId) || entry.entryNationId == claimedNationId);

    /// <summary>
    /// Cross proof (redesign phase 7, traveller types L4): two fields of two
    /// different papers (both known and not the same paper) that contradict
    /// (PaperChecks.Contradict: one compared category, values that differ),
    /// one of them a tell. The stated value is the first paper's (in paper
    /// order, whichever side was picked first) and the other paper's value
    /// is what it is held against; neither is named as the forgery.
    /// </summary>
    private static Discrepancy CrossProof(CompareEvidence a, CompareEvidence b)
    {
        if (a.document < 0 || b.document < 0 || a.document == b.document)
            return null;
        if (!(a.isAnachronism || b.isAnachronism) || !PaperChecks.Contradict(a.category, a.value, b.category, b.value))
            return null;

        CompareEvidence first = a.document < b.document ? a : b;
        CompareEvidence second = a.document < b.document ? b : a;
        return new Discrepancy
        {
            category = first.category,
            documentValue = first.value,
            expectedValue = second.value,
            provedBy = DiscrepancyProof.CrossMismatch,
            source = EvidenceKind.DocumentField,
            statementDocument = first.document,
            otherDocument = second.document
        };
    }

    /// <summary>
    /// Record proof: the statement disagrees with the agency's record of who
    /// this traveller is (no era claim involved). Another person's record, or a
    /// row with no value, proves nothing (the audit's Phase 0: any record row
    /// proved, and another traveller's date always differs); the owner is
    /// matched as every value is (Values.Match).
    /// </summary>
    private static Discrepancy RecordProof(CompareEvidence statement, CompareEvidence record, string travellerName)
    {
        if (string.IsNullOrWhiteSpace(record.value) || string.IsNullOrWhiteSpace(travellerName) || !Values.Match(record.recordOwner, travellerName))
            return null;
        if (Values.Match(statement.value, record.value))
            return null;

        return new Discrepancy
        {
            category = statement.category,
            documentValue = statement.value,
            expectedValue = record.value,
            provedBy = DiscrepancyProof.RecordMismatch,
            source = statement.kind,
            statementDocument = PaperOf(statement)
        };
    }

    /// <summary>The paper a statement is printed on (a document field's index in the case), or -1 for a spoken or worn statement or an unknown paper.</summary>
    private static int PaperOf(CompareEvidence statement) =>
        statement.kind == EvidenceKind.DocumentField && statement.document >= 0 ? statement.document : -1;

    /// <summary>
    /// Documents a proof. False, with nothing added, when the proof is null or
    /// its category is already documented: one discrepancy per category is
    /// enough evidence, whatever its source.
    /// </summary>
    public bool Add(Discrepancy proof)
    {
        if (proof == null)
            return false;
        if (!_categories.Add(proof.category))
        {
            // A paper's proof replaces a hint of the same category (an answer proves nothing, so it must not hide the paper that does).
            int hint = _items.FindIndex(d => d.category == proof.category && d.source == EvidenceKind.Answer);
            if (hint < 0 || proof.source == EvidenceKind.Answer)
                return false;
            _items[hint] = proof;
            return true;
        }

        _items.Add(proof);
        return true;
    }

    /// <summary>
    /// The evidence a denial counts (Saleh, 2026-09-26: "two papers that disagree prove a lie; answers only
    /// hint"): the discrepancies that do not rest on a spoken answer. An answer is still logged and shown, but
    /// a denial resting on answers alone is unproven (VerdictRules.IsUnprovenDenial).
    /// </summary>
    public int DenialEvidenceCount
    {
        get
        {
            int n = 0;
            foreach (Discrepancy d in _items)
                if (d.source != EvidenceKind.Answer)
                    n++;
            return n;
        }
    }

    /// <summary>True for a statement row: a document field, a spoken answer or a worn garment.</summary>
    private static bool IsStatement(EvidenceKind kind) =>
        kind == EvidenceKind.DocumentField || kind == EvidenceKind.Answer || kind == EvidenceKind.Appearance;
}
