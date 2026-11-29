using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

/// <summary>
/// Family records (audit pc-09): a traveller whose own record is missing has a
/// relative's record instead. The Records lookup finds it by the shared surname.
/// </summary>
public class FamilyRecordsTests
{
    private static string Text(string key) => key switch
    {
        "records.row.name" => "Name",
        "records.row.relation" => "Relation",
        "records.row.origin" => "Origin",
        "records.row.note" => "Note",
        "records.group.registry" => "REGISTRY ENTRY",
        "records.relation.father" => "Father of {0}",
        "records.relation.sister" => "Sister of {0}",
        "records.kin.father" => "Joram",
        "records.kin.sister" => "Ilse",
        "records.note.kin" => "Kin record. The record of the traveller is missing.",
        _ => key
    };

    [Test]
    public void Surname_IsTheLastWord_OrTheWholeNameWhenThereIsOne()
    {
        Assert.AreEqual("Venn", FamilyRecords.Surname("Mara Venn"));
        Assert.AreEqual("Venn", FamilyRecords.Surname("  Mara  Anne Venn "));
        Assert.AreEqual("Bjorn", FamilyRecords.Surname("Bjorn"));
    }

    [Test]
    public void MissingDay_IsOneDayOnly()
    {
        Assert.IsTrue(FamilyRecords.IsMissingDay(FamilyRecords.MissingDay));
        Assert.IsFalse(FamilyRecords.IsMissingDay(FamilyRecords.MissingDay + 1));
        Assert.IsFalse(FamilyRecords.IsMissingDay(0));
    }

    [Test]
    public void Relative_Father_SharesTheSurnameAndNamesTheTraveller()
    {
        CitizenRecord rec = FamilyRecords.Relative("Mara Venn", Kin.Father, "Norvik (Medieval)", Text);
        Assert.AreEqual("Joram Venn", rec.FullName);
        Assert.AreEqual(Kin.Father, rec.Kin);
        Assert.AreEqual("Mara Venn", rec.RelativeOf);
        Assert.IsTrue(string.IsNullOrWhiteSpace(rec.Number));
        RecordRow[] rows = rec.Groups.SelectMany(g => g.Rows).ToArray();
        Assert.AreEqual("Father of Mara Venn", rows.Single(r => r.Label == "Relation").Value);
        Assert.AreEqual("Norvik (Medieval)", rows.Single(r => r.Label == "Origin").Value);
        Assert.IsFalse(rows.Any(r => r.IsEvidence), "a relative's row is never the traveller's evidence");
    }

    [Test]
    public void Relative_Sister_UsesTheSisterWords()
    {
        CitizenRecord rec = FamilyRecords.Relative("Mara Venn", Kin.Sister, "Norvik (Medieval)", Text);
        Assert.AreEqual("Ilse Venn", rec.FullName);
        Assert.AreEqual("Sister of Mara Venn", rec.Groups.SelectMany(g => g.Rows).Single(r => r.Label == "Relation").Value);
    }

    [Test]
    public void OrdinaryRecord_HasNoRelation()
    {
        var rec = new CitizenRecord("Oren Hale", "552-1804-33", null);
        Assert.IsNull(rec.Kin);
        Assert.IsNull(rec.RelativeOf);
    }

    [Test]
    public void RecordsLookup_FindsTheRelativeBySurname()
    {
        var registry = new CitizenRegistry();
        registry.Add(new CitizenRecord("Oren Hale", "552-1804-33", new[] { new RecordGroup("R", new[] { new RecordRow("Name", "Oren Hale", ClueCategory.Name) }) }));
        registry.Add(FamilyRecords.Relative("Mara Venn", Kin.Father, "Norvik (Medieval)", Text));
        var index = new CaseIndex();
        index.SetDay(IndexEntries.Records(registry, "{0} · {1}"));

        IReadOnlyList<ResultGroup> own = index.Search(SearchQuery.Parse("Mara Venn"), TabOrder.Default, 1, AppTab.Records);
        Assert.AreEqual("Joram Venn", registry.Records[own[0].Hits[0].Entry.Item].FullName, "the traveller has no record of their own: the one on file is the father's, which names them");
        IReadOnlyList<ResultGroup> bySurname = index.Search(SearchQuery.Parse("venn"), TabOrder.Default, 1, AppTab.Records);
        Assert.AreEqual("Joram Venn", registry.Records[bySurname[0].Hits[0].Entry.Item].FullName);
    }
}
