using System.Linq;
using NUnit.Framework;

/// <summary>
/// The missing-record day's pick (audit pc-09 rest): the traveller whose record is missing is never a
/// forger, so a liar keeps the record proof and an honest traveller gets no citable "No record on file".
/// </summary>
public class MissingRecordPickTests
{
    private static CaseInstance Case(int index, string name, bool forger)
    {
        var inst = new CaseInstance { caseIndex = index, visitorGivenName = name, originLabel = "Norvik (Medieval)" };
        if (forger)
            inst.recordTells = new[] { new RecordTell(0, ClueCategory.Name, "False") };
        return inst;
    }

    [Test]
    public void BuildRegistry_OnTheMissingDay_SkipsACaseWithRecordTells()
    {
        var cases = new[] { Case(1, "Mara Venn", true), Case(2, "Bjorn Hale", false), Case(3, "Ilo Kast", false) };
        CitizenRegistry registry = CaseFactory.BuildRegistry(cases, true, FamilyRecords.MissingDay);
        string[] relatives = registry.Records.Where(r => r.RelativeOf != null).Select(r => r.RelativeOf).ToArray();
        CollectionAssert.AreEqual(new[] { "Bjorn Hale" }, relatives);
    }
}
