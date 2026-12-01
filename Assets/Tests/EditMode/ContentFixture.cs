using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;

/// <summary>
/// The published content (Assets/Data/World/world_source.json) as the pure
/// tests read it: the fault canon and the issuing offices (the document
/// design spec, D4, D9), read the way Generate World reads them (every field
/// verbatim), so the tests hold the real table rather than a copy of it.
/// </summary>
public static class ContentFixture
{
    private const string SourcePath = "Assets/Data/World/world_source.json";

    /// <summary>The source's root.</summary>
    private static ContentNode Root([CallerFilePath] string here = "")
    {
        string path = File.Exists(SourcePath)
            ? SourcePath
            : Path.Combine(Path.GetDirectoryName(here), "..", "..", "..", SourcePath);
        return ContentJson.Parse(File.ReadAllText(path));
    }

    /// <summary>A member's text (blank when absent).</summary>
    private static string Text(ContentNode node, string key) => node.Get(key)?.Text ?? string.Empty;

    /// <summary>Every line a traveller says in the speech bubble, as (where, text): the voice rows' text and then, the confront rows' and replies' text, the missing-form replies' text and the dialog lines' text.</summary>
    public static List<(string where, string text)> TravellerLines()
    {
        var lines = new List<(string, string)>();
        ContentNode root = Root();
        void Rows(string where, ContentNode rows, params string[] keys)
        {
            int i = 0;
            foreach (ContentNode row in rows?.Items ?? new ContentNode[0])
            {
                i++;
                foreach (string key in keys)
                    if (row.Get(key) != null)
                        lines.Add(($"{where}[{i}].{key}", row.Get(key).Text));
            }
        }
        ContentNode interview = root.Get("interview");
        foreach (KeyValuePair<string, ContentNode> group in interview.Get("voices").Members)
            if (group.Key != "waiverPad") // waiverPad.reply is a verdict word (Signs, Refuses), not a line
                Rows("interview.voices." + group.Key, group.Value, "text", "then");
        Rows("interview.voices.waiverPad", interview.Get("voices").Get("waiverPad"), "text");
        Rows("interview.confront.prompts", interview.Get("confront").Get("prompts"), "text", "then");
        Rows("interview.confront.replies", interview.Get("confront").Get("replies"), "text");
        Rows("interview.missingFormReplies", interview.Get("missingFormReplies"), "text");
        foreach (ContentNode dialog in root.Get("dialogs").Items)
            foreach (ContentNode node in dialog.Get("nodes")?.Items ?? new ContentNode[0])
                Rows($"dialogs.{Text(dialog, "id")}.{Text(node, "id")}", node.Get("lines"), "text");
        return lines;
    }

    /// <summary>The longest origin label a traveller can name ("Place (Era)", OriginLabels.Format of every published place and its era's name): the {place} of a claim line.</summary>
    public static string LongestOriginLabel()
    {
        ContentNode root = Root();
        Dictionary<string, string> eras = root.Get("eras").Items.ToDictionary(e => Text(e, "id"), e => Text(e, "displayName"));
        return root.Get("places").Items
            .Select(p => OriginLabels.Format(Text(p, "displayName"), eras.TryGetValue(Text(p, "era"), out string era) ? era : null))
            .OrderByDescending(l => l.Length).First();
    }

    /// <summary>The most characters a traveller line may hold in the transcript (interview.maxLineChars).</summary>
    public static int MaxLineChars() => int.Parse(Text(Root().Get("interview"), "maxLineChars"));

    /// <summary>The published fault canon (agency.faults), in order.</summary>
    public static List<FaultEntry> Faults() =>
        Root().Get("agency").Get("faults").Items.Select(n => new FaultEntry
        {
            id = Text(n, "id"),
            form = Text(n, "form"),
            field = Text(n, "field"),
            lie = Text(n, "lie"),
            directive = Text(n, "directive"),
            variant = Text(n, "variant"),
            optional = Text(n, "optional") == "true",
            against = Text(n, "against"),
            note = Text(n, "note")
        }).ToList();

    /// <summary>Each country's id and passport cover colour (countries[].passport.cover), in order.</summary>
    public static List<(string id, string cover)> PassportCovers() =>
        Root().Get("countries").Items.Select(n => (Text(n, "id"), Text(n.Get("passport"), "cover"))).ToList();

    /// <summary>The premades' ids (premades[].id), in order.</summary>
    public static List<string> PremadeIds() => Root().Get("premades").Items.Select(n => Text(n, "id")).ToList();

    /// <summary>Each day plan's premade fields (days[]: day, premades, famousPerDay, the forced slots' premades), in order.</summary>
    public static List<DayPremades> DayPremadeFields() =>
        Root().Get("days").Items.Select(n => new DayPremades
        {
            day = int.Parse(Text(n, "day")),
            pool = (n.Get("premades")?.Items ?? new ContentNode[0]).Select(p => p.Text).ToList(),
            famousPerDay = string.IsNullOrEmpty(Text(n, "famousPerDay")) ? 0 : int.Parse(Text(n, "famousPerDay")),
            forced = (n.Get("forced")?.Items ?? new ContentNode[0]).Select(f => Text(f, "premade")).Where(p => p.Length > 0).ToList()
        }).ToList();

    /// <summary>One day plan's premade fields as the source holds them.</summary>
    public sealed class DayPremades
    {
        /// <summary>The day number.</summary>
        public int day;

        /// <summary>The day's pool (days[].premades).</summary>
        public List<string> pool;

        /// <summary>How many famous travellers the run's draw seats (days[].famousPerDay; 0 when absent).</summary>
        public int famousPerDay;

        /// <summary>The premades of the day's forced slots (the authored story beats).</summary>
        public List<string> forced;
    }

    /// <summary>The issuing offices (agency.offices), in order.</summary>
    public static List<AgencyOffice> Offices() =>
        Root().Get("agency").Get("offices").Items.Select(n => new AgencyOffice
        {
            id = Text(n, "id"),
            name = Text(n, "name"),
            shape = Text(n, "shape"),
            ink = Text(n, "ink"),
            legend = Text(n, "legend"),
            forgedLegend = Text(n, "forgedLegend"),
            forms = n.Get("forms").Items.Select(f => f.Text).ToList()
        }).ToList();

    /// <summary>One day plan as the progression tests read it (days[]: day, queue, lies, kinds, rules, forced slots).</summary>
    public sealed class DayRow
    {
        /// <summary>The day number.</summary>
        public int day;

        /// <summary>How many travellers the day queues.</summary>
        public int queue;

        /// <summary>The lies the day enables, in the plan's order.</summary>
        public List<LieKind> lies;

        /// <summary>The day's kinds: the traveller kind, its weight and whether the entry is honest.</summary>
        public List<(TravellerKind kind, float weight, bool honest)> kinds;

        /// <summary>The day's rules as (type, asset), read from rules[] by asset name.</summary>
        public List<(TravelRuleType type, string asset)> rules;

        /// <summary>The slots of the day's forced entries (an authored story beat, a premade).</summary>
        public List<int> forcedSlots;
    }

    /// <summary>Every day plan (days[]) with its rules typed, in order.</summary>
    public static List<DayRow> Days()
    {
        ContentNode root = Root();
        var types = root.Get("rules").Items.ToDictionary(r => Text(r, "asset"), r => (TravelRuleType)System.Enum.Parse(typeof(TravelRuleType), Text(r, "type")));
        return root.Get("days").Items.Select(n => new DayRow
        {
            day = int.Parse(Text(n, "day")),
            queue = int.Parse(Text(n, "queue")),
            lies = (n.Get("lies")?.Items ?? new ContentNode[0]).Select(l => (LieKind)System.Enum.Parse(typeof(LieKind), l.Text)).ToList(),
            kinds = n.Get("kinds").Items.Select(k => ((TravellerKind)System.Enum.Parse(typeof(TravellerKind), Text(k, "kind")),
                                                      string.IsNullOrEmpty(Text(k, "weight")) ? 1f : float.Parse(Text(k, "weight"), System.Globalization.CultureInfo.InvariantCulture),
                                                      Text(k, "honest") == "true")).ToList(),
            rules = (n.Get("rules")?.Items ?? new ContentNode[0]).Select(r => (types[r.Text], r.Text)).ToList(),
            forcedSlots = (n.Get("forced")?.Items ?? new ContentNode[0]).Select(f => int.Parse(Text(f, "slot"))).ToList()
        }).ToList();
    }
}
