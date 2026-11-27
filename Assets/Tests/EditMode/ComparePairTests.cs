using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// The compare pair (piece 10): the one rule for every surface (the PC's
/// rows, the desk paper's rows, the bubble's answer, a garment). A first pick
/// waits, a second pairs, a pick after a pair starts a new comparison, and a
/// value picked again (the same key, on either surface) clears it. MATCH is
/// decided on each side's CompareEvidence.MatchValue. PickKeys names every
/// pickable value once.
/// </summary>
public class ComparePairTests
{
    private static ComparePick Doc(int doc, int field, string value, ClueCategory c = ClueCategory.Currency) =>
        new ComparePick(PickKeys.Field(doc, field), "Travel Passport · Coin of Issue", value,
                        CompareEvidence.FromDocumentField(new DocumentField { category = c, value = value }, 0));

    private static ComparePick Book(string value, string nation = "greece", string era = "ancient") =>
        new ComparePick(PickKeys.BookRow(ClueCategory.Currency, nation, era), "Currency Ledger · Periclean Athens", value,
                        CompareEvidence.ForReferenceEntry(ClueCategory.Currency, value, nation, era, "Periclean Athens"));

    [Test]
    public void FirstPick_Pending()
    {
        var pair = new ComparePair();
        Assert.IsFalse(pair.HasA);
        Assert.AreEqual(CompareStep.Pending, pair.Select(Doc(0, 2, "Silver drachma (owl)")));
        Assert.IsTrue(pair.HasA);
        Assert.IsFalse(pair.IsPaired);
        Assert.AreEqual(PickKeys.Field(0, 2), pair.A.Key);
    }

    [Test]
    public void SecondPick_Paired()
    {
        var pair = new ComparePair();
        pair.Select(Doc(0, 2, "Silver drachma (owl)"));
        Assert.AreEqual(CompareStep.Paired, pair.Select(Book("Silver drachma (owl)")));
        Assert.IsTrue(pair.IsPaired);
        Assert.AreEqual(PickKeys.Field(0, 2), pair.A.Key);
        Assert.AreEqual(PickKeys.BookRow(ClueCategory.Currency, "greece", "ancient"), pair.B.Key);
        Assert.AreEqual("Silver drachma (owl)", pair.B.Shown);
        Assert.AreEqual(EvidenceKind.ReferenceEntry, pair.B.Evidence.kind);
    }

    [Test]
    public void SameKeyAsA_Clears()
    {
        var pair = new ComparePair();
        pair.Select(Doc(0, 2, "Silver drachma (owl)"));
        Assert.AreEqual(CompareStep.Cleared, pair.Select(Doc(0, 2, "Silver drachma (owl)")), "the same field picked again, on either surface");
        Assert.IsFalse(pair.HasA);
        Assert.IsFalse(pair.IsPaired);
    }

    [Test]
    public void SameKeyAsB_Clears()
    {
        var pair = new ComparePair();
        pair.Select(Doc(0, 2, "a"));
        pair.Select(Book("b"));
        Assert.AreEqual(CompareStep.Cleared, pair.Select(Book("b")));
        Assert.IsFalse(pair.HasA);
        Assert.IsFalse(pair.IsPaired);
    }

    [Test]
    public void ThirdPick_StartsNewWithItAsA()
    {
        var pair = new ComparePair();
        pair.Select(Doc(0, 2, "a"));
        pair.Select(Book("b"));
        Assert.AreEqual(CompareStep.Pending, pair.Select(Doc(1, 1, "c")));
        Assert.IsTrue(pair.HasA);
        Assert.IsFalse(pair.IsPaired);
        Assert.AreEqual(PickKeys.Field(1, 1), pair.A.Key);
    }

    [Test]
    public void BlankKeys_NeverMatchEachOther()
    {
        var pair = new ComparePair();
        var noKey = new ComparePick(null, "x", "a", default);
        var blank = new ComparePick("  ", "y", "a", default);
        pair.Select(noKey);
        Assert.AreEqual(CompareStep.Paired, pair.Select(blank), "two keyless picks pair instead of clearing");
        Assert.AreEqual(CompareStep.Pending, pair.Select(new ComparePick("", "z", "a", default)));
    }

    [Test]
    public void Matches_UsesMatchValue_Garment()
    {
        var pair = new ComparePair();
        pair.Select(new ComparePick(PickKeys.Garment(0), "Traveller · OUTFIT", "Ionic chiton",
                                    CompareEvidence.ForAppearance(Looks.EvidenceCategory, "Chiton and himation", false)));
        pair.Select(new ComparePick(PickKeys.BookRow(Looks.EvidenceCategory, "greece", "ancient"), "Costume Guide · Periclean Athens", "Chiton and himation",
                                    CompareEvidence.ForReferenceEntry(Looks.EvidenceCategory, "Chiton and himation", "greece", "ancient", "Periclean Athens")));
        Assert.IsTrue(pair.Matches, "a garment shows its item but matches on its place's Culture value");
    }

    [Test]
    public void Matches_CaseInsensitiveTrimmed()
    {
        var pair = new ComparePair();
        pair.Select(Doc(0, 2, "  Silver Drachma (OWL) "));
        pair.Select(Book("silver drachma (owl)"));
        Assert.IsTrue(pair.Matches);
    }

    [Test]
    public void Mismatch_Differs()
    {
        var pair = new ComparePair();
        pair.Select(Doc(0, 2, "Silver denarius"));
        pair.Select(Book("Silver drachma (owl)"));
        Assert.IsFalse(pair.Matches);
        var single = new ComparePair();
        single.Select(Doc(0, 2, "x"));
        Assert.IsFalse(single.Matches, "no match before a pair");
    }

    [Test]
    public void Clear_EmptiesBoth()
    {
        var pair = new ComparePair();
        pair.Select(Doc(0, 2, "a"));
        pair.Select(Book("b"));
        pair.Clear();
        Assert.IsFalse(pair.HasA);
        Assert.IsFalse(pair.IsPaired);
        Assert.AreEqual(CompareStep.Pending, pair.Select(Book("b")), "a cleared pair starts again");
    }

    [Test]
    public void PickKeys_Formats()
    {
        Assert.AreEqual("field:0:2", PickKeys.Field(0, 2));
        Assert.AreEqual("line:5", PickKeys.Line(5));
        Assert.AreEqual("garment:1", PickKeys.Garment(1));
        Assert.AreEqual("book:Currency:greece:ancient", PickKeys.BookRow(ClueCategory.Currency, "greece", "ancient"));
        Assert.AreEqual("record:552-1804-33:BirthDate", PickKeys.Record(ClueCategory.BirthDate, "552-1804-33"));
    }

    /// <summary>A record's Born row as the Records app picks it (EvidencePicks.ForRecord's key and evidence).</summary>
    private static ComparePick RecordBorn(string name, string born, string number = null)
    {
        var record = new CitizenRecord(name, number, new[]
        {
            new RecordGroup("REGISTRY ENTRY", new[] { new RecordRow("Name", name, ClueCategory.Name), new RecordRow("Born", born, ClueCategory.BirthDate) })
        });
        RecordRow row = record.Groups[0].Rows[1];
        return new ComparePick(PickKeys.Record(row.Category, record.Id), "Records · Born", row.Value,
                               CompareEvidence.ForRecordField(row.Category, row.Value, record.FullName));
    }

    [Test]
    public void TwoRecordsSameRow_AreTwoPicks()
    {
        // Audit R4-009: the key names whose record it is, so a second record's Born row pairs instead of clearing.
        var pair = new ComparePair();
        Assert.AreEqual(CompareStep.Pending, pair.Select(RecordBorn("Alice", "3 May 1131")));
        Assert.AreEqual(CompareStep.Paired, pair.Select(RecordBorn("Bob", "9 Jun 1102")));
        Assert.AreEqual("9 Jun 1102", pair.B.Shown);
        Assert.AreEqual(CompareStep.Cleared, pair.Select(RecordBorn("Bob", "9 Jun 1102")), "the same record's row again is the same pick");
    }

    [Test]
    public void PickKeys_RecordRowsKeyedByRecord()
    {
        Assert.AreNotEqual(PickKeys.Record(ClueCategory.BirthDate, "Alice"), PickKeys.Record(ClueCategory.BirthDate, "Bob"));
        Assert.AreNotEqual(PickKeys.Record(ClueCategory.BirthDate, "Alice"), PickKeys.Record(ClueCategory.Name, "Alice"));
        Assert.AreEqual(RecordBorn("Oren Hale", "2 Feb 2117", "552-1804-33").Key, PickKeys.Record(ClueCategory.BirthDate, "552-1804-33"), "a numbered record is keyed by its number");
    }

    [Test]
    public void PickKeys_SameFieldSameKey()
    {
        Assert.AreEqual(PickKeys.Field(1, 0), PickKeys.Field(1, 0), "the paper's row and the scanned copy's row");
        Assert.AreNotEqual(PickKeys.Field(1, 0), PickKeys.Field(0, 1));
        Assert.AreNotEqual(PickKeys.Field(1, 12), PickKeys.Field(11, 2));
    }

    [Test]
    public void PickKeys_KindsNeverCollide()
    {
        var keys = new HashSet<string>
        {
            PickKeys.Field(1, 1), PickKeys.Line(1), PickKeys.Garment(1),
            PickKeys.BookRow(ClueCategory.Currency, "1", "1"), PickKeys.Record(ClueCategory.Currency, "1"),
            PickKeys.BookRow(ClueCategory.Currency, null, null)
        };
        Assert.AreEqual(6, keys.Count);
    }

    [Test]
    public void ReadoutLine_MatchAndMismatchNameTheTwoThings()
    {
        const string fmt = "{0}  ·  {2}  vs  {4}";
        Assert.AreEqual("MATCH  ·  Periclean Athens  vs  today's rule",
                        CompareReadout.Line(FindingLook.Match, fmt, "MATCH", "MISMATCH", null, "Periclean Athens", "today's rule"));
        Assert.AreEqual("MISMATCH  ·  2 MAR 2150  vs  today  14 MAR 2150",
                        CompareReadout.Line(FindingLook.Differ, fmt, "MATCH", "MISMATCH", null, "2 MAR 2150", "today  14 MAR 2150"));
    }

    [Test]
    public void ReadoutWords_ADateAgainstTodayReadsValidOrExpiredTheOtherKindsMatch()
    {
        // value, rule, face and departure date keep MATCH and MISMATCH
        foreach (FindingKind k in new[] { FindingKind.Match, FindingKind.Differs, FindingKind.RuleMet, FindingKind.RuleBroken, FindingKind.DepartsToday, FindingKind.NotToday })
        {
            Assert.AreEqual("compare.match", CompareReadout.MatchKey(k), k.ToString());
            Assert.AreEqual("compare.mismatch", CompareReadout.MismatchKey(k), k.ToString());
        }
        // a Valid Until against today
        foreach (FindingKind k in new[] { FindingKind.StillValid, FindingKind.Expired })
        {
            Assert.AreEqual("board.chip.Valid", CompareReadout.MatchKey(k), k.ToString());
            Assert.AreEqual("board.chip.Expired", CompareReadout.MismatchKey(k), k.ToString());
        }
    }

    [Test]
    public void ReadoutLine_InfoPrintsTheNote()
    {
        Assert.AreEqual("That rule is not about the Name. Nothing logged.",
                        CompareReadout.Line(FindingLook.Info, "{0}", "MATCH", "MISMATCH", "That rule is not about the Name. Nothing logged.", "x", "y"));
    }
}
