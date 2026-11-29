using System;
using System.Linq;

/// <summary>Which relative's record stands in for a missing one (serialized nowhere; append-only anyway).</summary>
public enum Kin
{
    /// <summary>The traveller's father.</summary>
    Father,
    /// <summary>The traveller's sister.</summary>
    Sister
}

/// <summary>
/// Family records (audit pc-09): on the missing-record day one traveller has no
/// record of their own. Their father's or sister's record is on file instead,
/// with the traveller's surname and a Relation row naming them, so the clerk
/// verifies by family. Its rows are never evidence: the clerk reads them.
/// </summary>
public static class FamilyRecords
{
    /// <summary>The one day a traveller's record is missing (shortcut: a constant for one day; move it to the content library when more days use it).</summary>
    public const int MissingDay = 6;

    /// <summary>True on the day a traveller's record is missing.</summary>
    public static bool IsMissingDay(int day) => day == MissingDay;

    /// <summary>The last word of <paramref name="fullName"/> (the whole name when it has one word).</summary>
    public static string Surname(string fullName)
    {
        string[] words = (fullName ?? string.Empty).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        return words.Length > 0 ? words[words.Length - 1] : string.Empty;
    }

    /// <summary>
    /// The record of <paramref name="kin"/> of the traveller <paramref name="traveller"/>: the kin's given name
    /// (string records.kin.father or .sister) and the traveller's surname, the Relation row
    /// (records.relation.father or .sister, {0} = the traveller), the family's <paramref name="origin"/> and a note.
    /// </summary>
    public static CitizenRecord Relative(string traveller, Kin kin, string origin, Func<string, string> text)
    {
        string word = kin == Kin.Father ? "father" : "sister";
        string name = text("records.kin." + word) + " " + Surname(traveller);
        var rows = new[]
        {
            new RecordRow(text("records.row.name"), name),
            new RecordRow(text("records.row.relation"), string.Format(text("records.relation." + word), traveller)),
            new RecordRow(text("records.row.origin"), origin),
            new RecordRow(text("records.row.note"), text("records.note.kin"))
        };
        return new CitizenRecord(name, null, new[] { new RecordGroup(text("records.group.registry"), rows) }, kin, traveller);
    }
}
