using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using NUnit.Framework;

/// <summary>
/// Real speech must cover every line a traveller of a living tongue can say
/// (Saleh 2026-12-05). The lines are built the way the game builds them: each
/// template of the published content (world_source.json) is filled with
/// places, documents and values drawn for many seeded cases (Voices.Pick),
/// its spans and slots come from KeyWords, its key from RealSpeech. Then:
/// every key must be in tools/speech/keys.json (the extractor's list; a key
/// it lacks is written to tools/speech/runtime_extra_keys.json, which the
/// extractor merges); a fill never changes a key; each tongue's file in
/// Assets/Resources/Speech has a row for every key, and, once a translator
/// filled it (one text at least), a text for every key. Until then the test
/// of a tongue is skipped and prints its missing keys, so it runs as a report.
/// A filled text keeps its key's placeholders and the tongue's rules.
/// </summary>
public class SpeechCoverageTests
{
    private const int Cases = 30;

    /// <summary>The most characters a translated text may hold (placeholders as written): the bubble shrinks a long line to fit, and English lines hold 100 at most.</summary>
    private const int MaxTextChars = 140;

    private enum Mode { Claim, SayDoc, Say, Answer, Confront, Plain }

    private static readonly string[] Documents = { "Visa", "Departure Manifest", "Stranding Waiver", "Home Entry Permit 12", "Proof of Funds" };
    private static readonly string[] Extra = { "No Man's Land", "Home 12", "1897", "Please, papers 3 and 4" };

    private static string Root([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", ".."));

    private static string ExtraKeysPath() => Path.Combine(Root(), "tools", "speech", "runtime_extra_keys.json");

    private static ContentNode Source() => ContentJson.Parse(File.ReadAllText(Path.Combine(Root(), "Assets", "Data", "World", "world_source.json")));

    private static KeyWordRule Rule(ContentNode root)
    {
        ContentNode k = root.Get("translation").Get("keyWords");
        return new KeyWordRule
        {
            slots = k.Get("slots").Items.Select(i => i.Text).ToList(),
            words = k.Get("words").Items.Select(i => i.Text).ToList(),
            digits = k.Get("digits").Text == "true"
        };
    }

    /// <summary>Every template a traveller says, as (where, text, how its slots are filled): the content's lines, the same as tools/speech/extract_keys.py reads.</summary>
    private static List<(string where, string text, Mode mode)> Templates(ContentNode root)
    {
        var all = new List<(string, string, Mode)>();
        ContentNode iv = root.Get("interview");
        ContentNode v = iv.Get("voices");
        void Rows(string where, ContentNode rows, Mode mode, params string[] fields)
        {
            int i = 0;
            foreach (ContentNode row in rows?.Items ?? new ContentNode[0])
            {
                i++;
                foreach (string f in fields)
                    if (!string.IsNullOrEmpty(row.Get(f)?.Text))
                        all.Add(($"{where}[{i}].{f}", row.Get(f).Text, mode));
            }
        }
        Rows("interview.claims", iv.Get("claims"), Mode.Claim, "text");
        Rows("interview.voices.claims", v.Get("claims"), Mode.Claim, "text");
        all.Add(("interview.claims (no line: the place alone)", "{place}", Mode.Claim));
        if (!string.IsNullOrEmpty(iv.Get("requestReply")?.Text))
            all.Add(("interview.requestReply", iv.Get("requestReply").Text, Mode.SayDoc));
        Rows("interview.voices.handOver", v.Get("handOver"), Mode.SayDoc, "text");
        Rows("interview.voices.missingForms", v.Get("missingForms"), Mode.SayDoc, "text");
        Rows("interview.missingFormReplies", iv.Get("missingFormReplies"), Mode.SayDoc, "text");
        Rows("interview.voices.spoken", v.Get("spoken"), Mode.Say, "text");
        Rows("interview.requests", iv.Get("requests"), Mode.Say, "reply");
        Rows("interview.voices.smallTalk", v.Get("smallTalk"), Mode.Say, "text");
        Rows("interview.kindSmallTalk", iv.Get("kindSmallTalk"), Mode.Say, "text");
        foreach (string kind in new[] { "places", "eras" })
            foreach (ContentNode p in root.Get(kind).Items)
            {
                int i = 0;
                foreach (ContentNode s in p.Get("smallTalk")?.Items ?? new ContentNode[0])
                    all.Add(($"{kind}.{(p.Get("id") ?? p.Get("displayName")).Text}.smallTalk[{++i}]", s.Text, Mode.Say));
            }
        Rows("interview.voices.reactions", v.Get("reactions"), Mode.Say, "text", "then");
        Rows("interview.reactions", iv.Get("reactions"), Mode.Say, "text", "then");
        Rows("interview.voices.slips", v.Get("slips"), Mode.Say, "text");
        Rows("interview.slips", iv.Get("slips"), Mode.Say, "text");
        Rows("interview.voices.waiverPad", v.Get("waiverPad"), Mode.Say, "text");
        Rows("interview.waiverPad.replies", iv.Get("waiverPad").Get("replies"), Mode.Say, "text");
        Rows("interview.voices.confront", v.Get("confront"), Mode.Confront, "text");
        Rows("interview.confront.replies", iv.Get("confront").Get("replies"), Mode.Confront, "text");
        foreach (ContentNode q in root.Get("questions").Items)
        {
            string id = q.Get("id").Text;
            if (!string.IsNullOrEmpty(q.Get("answer")?.Text))
                all.Add(($"questions.{id}.answer", q.Get("answer").Text, Mode.Answer));
            int i = 0;
            foreach (ContentNode o in q.Get("overrides")?.Items ?? new ContentNode[0])
                if (!string.IsNullOrEmpty(o.Get("answer")?.Text))
                    all.Add(($"questions.{id}.overrides[{++i}].answer", o.Get("answer").Text, Mode.Answer));
        }
        Rows("interview.voices.answers", v.Get("answers"), Mode.Answer, "text");
        foreach (ContentNode dialog in root.Get("dialogs").Items)
            foreach (ContentNode node in dialog.Get("nodes")?.Items ?? new ContentNode[0])
            {
                var lines = new List<ContentNode>(node.Get("lines")?.Items ?? new ContentNode[0]);
                foreach (ContentNode choice in node.Get("choices")?.Items ?? new ContentNode[0])
                    lines.AddRange(choice.Get("lines")?.Items ?? new ContentNode[0]);
                foreach (ContentNode line in lines)
                    if (line.Get("speaker")?.Text == "Traveller" && !string.IsNullOrEmpty(line.Get("text")?.Text))
                        all.Add(($"dialogs.{dialog.Get("id").Text}.{node.Get("id").Text}.{line.Get("id")?.Text}", line.Get("text").Text, Mode.Plain));
            }
        return all;
    }

    /// <summary>The fills the cases draw from: the places' labels, their facts' values and their names, and some hard ones.</summary>
    private static (List<string> places, List<string> values) Pools(ContentNode root)
    {
        var eras = root.Get("eras").Items.ToDictionary(e => e.Get("id").Text, e => e.Get("displayName").Text);
        var places = new List<string>();
        var values = new List<string>(Extra);
        foreach (ContentNode p in root.Get("places").Items)
        {
            places.Add(OriginLabels.Format(p.Get("displayName").Text, eras.TryGetValue(p.Get("era").Text, out string era) ? era : null));
            foreach (ContentNode f in p.Get("facts")?.Items ?? new ContentNode[0])
                values.Add(f.Get("value").Text);
            foreach (ContentNode n in p.Get("maleNames")?.Items ?? new ContentNode[0])
                values.Add(n.Text);
        }
        places.Add("Home (Ancient)");
        return (places, values);
    }

    /// <summary>The line as the game builds it (InterviewScript's Say, AnswerLine, Confront and Opening): its text, spans and slots.</summary>
    private static (string text, IReadOnlyList<(int, int)> english, IReadOnlyList<(int, int, string)> slots) Build(string template, Mode mode, KeyWordRule rule, string place, string document, string value, string other)
    {
        string Fill2(string t, string a, string av, string b, string bv) => Interview.Fill(Interview.Fill(t, a, av), b, bv);
        switch (mode)
        {
            case Mode.Claim:
            {
                var fills = new Dictionary<string, string> { { Interview.PlaceToken, place } };
                return (Interview.Fill(template, Interview.PlaceToken, place), KeyWords.Spans(template, fills, rule), KeyWords.OpenSlots(template, fills, rule));
            }
            case Mode.SayDoc:
            case Mode.Say:
            {
                string doc = mode == Mode.SayDoc ? document : null;
                var fills = new Dictionary<string, string> { { Interview.PlaceToken, place }, { Interview.DocumentToken, doc } };
                return (Fill2(template, Interview.PlaceToken, place, Interview.DocumentToken, doc), KeyWords.Spans(template, fills, rule), KeyWords.OpenSlots(template, fills, rule));
            }
            case Mode.Answer:
            {
                var fills = new Dictionary<string, string> { { Interview.ValueToken, value }, { Interview.PlaceToken, place } };
                return (Fill2(template, Interview.ValueToken, value, Interview.PlaceToken, place), KeyWords.Spans(template, fills, rule, Interview.ValueToken),
                        KeyWords.OpenSlots(template, fills, rule, Interview.ValueToken));
            }
            case Mode.Confront:
            {
                var said = new Dictionary<string, string> { { Interview.ValueToken, value }, { Confrontations.OtherToken, other }, { Interview.PlaceToken, place } };
                return (Confrontations.Fill(template, said), KeyWords.Spans(template, said, rule), KeyWords.OpenSlots(template, said, rule));
            }
            default:
                return (template, KeyWords.Spans(template, null, rule), KeyWords.OpenSlots(template, null, rule));
        }
    }

    /// <summary>Every key the cases give, each with its first template's place, and the keys that changed with the fills (a template giving two keys).</summary>
    private static Dictionary<string, string> DerivedKeys(out List<string> unstable)
    {
        ContentNode root = Source();
        KeyWordRule rule = Rule(root);
        (List<string> places, List<string> values) = Pools(root);
        var keys = new Dictionary<string, string>();
        unstable = new List<string>();
        foreach ((string where, string text, Mode mode) in Templates(root))
        {
            string first = null;
            for (int seed = 0; seed < Cases; seed++)
            {
                string place = places[Voices.Pick(seed, where + "|place", places.Count)];
                string document = Documents[Voices.Pick(seed, where + "|document", Documents.Length)];
                string value = values[Voices.Pick(seed, where + "|value", values.Count)];
                string other = values[Voices.Pick(seed, where + "|other", values.Count)];
                var line = Build(text, mode, rule, place, document, value, other);
                string key = RealSpeech.Key(line.text, line.english, line.slots);
                if (first == null)
                    first = key;
                else if (key != first && !unstable.Contains(where))
                    unstable.Add($"{where}: '{first}' and '{key}' (place '{place}', value '{value}')");
                if (!keys.ContainsKey(key))
                    keys[key] = where;
            }
        }
        return keys;
    }

    private static Dictionary<string, string> KeysJson() =>
        ContentJson.Parse(File.ReadAllText(Path.Combine(Root(), "tools", "speech", "keys.json"))).Items.ToDictionary(r => r.Get("key").Text, r => r.Get("en").Text);

    private static void WriteExtra(Dictionary<string, string> keys, IEnumerable<string> missing)
    {
        var sb = new StringBuilder("[\n");
        foreach (string key in missing)
            sb.Append(" {\"key\": ").Append(Quote(key)).Append(", \"where\": ").Append(Quote(keys[key])).Append("},\n");
        string text = sb.ToString().TrimEnd('\n', ',') + "\n]\n";
        File.WriteAllText(ExtraKeysPath(), text, new UTF8Encoding(false));
    }

    private static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    [Test]
    public void AFillNeverChangesAKey_AndEveryKeyIsInKeysJson()
    {
        Dictionary<string, string> keys = DerivedKeys(out List<string> unstable);
        Assert.IsEmpty(unstable, "a template must give one key whatever its fills:\n" + string.Join("\n", unstable.Take(10)));
        Dictionary<string, string> listed = KeysJson();
        List<string> missing = keys.Keys.Where(k => !listed.ContainsKey(k)).ToList();
        if (missing.Count > 0)
            WriteExtra(keys, missing);
        Assert.IsEmpty(missing, $"{missing.Count} keys are not in tools/speech/keys.json (written to tools/speech/runtime_extra_keys.json; run py tools/speech/extract_keys.py --tables to merge them):\n" +
                                string.Join("\n", missing.Take(10).Select(k => $"{keys[k]}: {k}")));
        List<string> unreached = listed.Keys.Where(k => !keys.ContainsKey(k)).ToList();
        Assert.IsEmpty(unreached, $"{unreached.Count} keys of keys.json are never built by the content (the extractor and the game disagree):\n" + string.Join("\n", unreached.Take(10)));
        Assert.Greater(keys.Count, 500, "the content gives its real key list");
    }

    private static string TablePath(string tongue) => Path.Combine(Root(), "Assets", "Resources", "Speech", tongue + ".json");

    [TestCase("greek")]
    [TestCase("arabic")]
    [TestCase("italian")]
    [TestCase("german")]
    [TestCase("chinese")]
    [TestCase("japanese")]
    public void TheTableHasARowForEveryKey_AndATextOnceFilled(string tongue)
    {
        Dictionary<string, string> listed = KeysJson();
        var rows = SpeechTable.Rows(File.ReadAllText(TablePath(tongue)));
        var byKey = new Dictionary<string, string>();
        foreach ((string key, string en, string text) in rows)
            byKey[key] = text;
        Assert.AreEqual(rows.Count, byKey.Count, "a key is in the file twice");

        List<string> noRow = listed.Keys.Where(k => !byKey.ContainsKey(k)).ToList();
        Assert.IsEmpty(noRow, $"{tongue}: {noRow.Count} keys of keys.json have no row (run py tools/speech/extract_keys.py --tables):\n" + string.Join("\n", noRow.Take(10)));

        Dictionary<string, string> derived = DerivedKeys(out _);
        List<string> notListed = derived.Keys.Where(k => !listed.ContainsKey(k)).ToList();
        if (notListed.Count > 0)
            WriteExtra(derived, notListed);
        Assert.IsEmpty(notListed, "keys the extractor lacks were written to tools/speech/runtime_extra_keys.json");

        List<string> blank = derived.Keys.Where(k => !byKey.TryGetValue(k, out string t) || string.IsNullOrWhiteSpace(t)).OrderBy(k => k).ToList();
        if (blank.Count == derived.Count)
        {
            System.Console.WriteLine($"{tongue}: not translated yet, {blank.Count} keys missing, for example:\n" + string.Join("\n", blank.Take(5)));
            Assert.Ignore($"{tongue}: its table is not filled yet ({blank.Count} keys have no text).");
        }
        Assert.IsEmpty(blank, $"{tongue}: {blank.Count} traveller lines have no text, for example:\n" + string.Join("\n", blank.Take(20)));
    }

    /// <summary>The characters a tongue's texts may hold besides ASCII punctuation and spaces, as ranges.</summary>
    private static bool Allowed(string tongue, char c)
    {
        if (c == ' ' || (c >= '!' && c <= '~'))
            return true;
        switch (tongue)
        {
            case "greek": return c >= 'Ͱ' && c <= 'Ͽ';
            case "arabic": return c >= '؀' && c <= 'ۿ' && ArabicShaper.CanShape(c.ToString(), out _);
            case "italian":
            case "german": return c >= 'À' && c <= 'ÿ' && c != '×' && c != '÷';
            case "chinese": return (c >= '一' && c <= '鿿') || (c >= '　' && c <= '〿') || (c >= '！' && c <= '～');
            default: return (c >= '぀' && c <= 'ヿ') || (c >= '一' && c <= '鿿') || (c >= '　' && c <= '〿') || (c >= '！' && c <= '～');
        }
    }

    [TestCase("greek")]
    [TestCase("arabic")]
    [TestCase("italian")]
    [TestCase("german")]
    [TestCase("chinese")]
    [TestCase("japanese")]
    public void AFilledTextKeepsItsPlaceholdersAndItsTonguesRules(string tongue)
    {
        Dictionary<string, string> listed = KeysJson();
        var problems = new List<string>();
        bool latin = tongue == "italian" || tongue == "german";
        foreach ((string key, string en, string text) in SpeechTable.Rows(File.ReadAllText(TablePath(tongue))))
        {
            if (string.IsNullOrWhiteSpace(text))
                continue;
            if (!listed.ContainsKey(key))
            {
                problems.Add($"'{key}': a key that keys.json does not list");
                continue;
            }
            List<string> want = RealSpeech.Placeholders(key).OrderBy(p => p).ToList();
            List<string> have = RealSpeech.Placeholders(text).OrderBy(p => p).ToList();
            if (!want.SequenceEqual(have))
                problems.Add($"'{key}': the text has {string.Join(" ", have)}, it needs {string.Join(" ", want)}");
            string plain = text;
            foreach (string p in have.Distinct())
                plain = plain.Replace(p, "");
            if (plain.IndexOfAny(new[] { '{', '}' }) >= 0)
                problems.Add($"'{key}': a brace outside a placeholder");
            if (text.Length > MaxTextChars)
                problems.Add($"'{key}': {text.Length} characters, at most {MaxTextChars}");
            foreach (char c in plain.Where(c => !Allowed(tongue, c)).Distinct())
                problems.Add($"'{key}': the character U+{(int)c:X4} is not allowed in {tongue}");
            if (!latin && plain.Any(c => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')))
                problems.Add($"'{key}': a Latin letter outside a placeholder (an English word stays English only as a placeholder)");
            if (tongue == "arabic" && !ArabicShaper.CanShape(text, out string unsupported))
                problems.Add($"'{key}': the shaper cannot shape {unsupported}");
        }
        Assert.IsEmpty(problems, $"{tongue}: {problems.Count} texts break the rules:\n" + string.Join("\n", problems.Take(20)));
    }
}
