using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The workbench's click-and-match (the PC workbench spec §4; lessons 2 and
/// D5: the player points, the game only confirms; a book or a rule is held
/// like a paper): a click on a value holds it (its outline shows, the answer
/// plate says "Pick a second thing."), a click
/// on another value compares the two through the one compare
/// (CompareController: the Domain's ComparePair, PairCompared, the Deviation
/// Report's proof are untouched) and the result is drawn as a dashed line
/// between the two values (MatchLines), said on the answer plate (the Lens
/// screen: a headline, "Matching data", "Discrepancy" or "No relation", over
/// the line written here) and, when it
/// means something, logged in the findings (FindingLog; FindingRules says
/// what a pair means, RuleChecks what a rule says of a value, AgainstToday
/// what the calendar says of a date). A rule of today's memo and the
/// calendar's today are held here (they are not values of the compare);
/// either held against a value is judged here. After a pair the compare is
/// let go at the end of the frame (every listener has read its sides), so the
/// two values show the result's outline, not the pick tint. A finding
/// clicked in the column opens both its documents and shows its line again.
/// A case starts and ends everything. Nothing is ever marked by itself.
/// </summary>
public sealed class MatchBoard : MonoBehaviour
{
    [Header("Parts")]
    /// <summary>The one compare (every pickable value on the PC and at the desk).</summary>
    [SerializeField] private CompareController compare;

    /// <summary>The app (the rows by key, the documents a finding opens).</summary>
    [SerializeField] private InvestigationApp app;

    /// <summary>The line over the two panes.</summary>
    [SerializeField] private MatchLines lines;

    /// <summary>The findings column.</summary>
    [SerializeField] private FindingsView findings;

    [Header("The answer plate: one plate per state, each in its role's colours")]
    /// <summary>Nothing held, nothing just compared: no plate (wired to nothing on the Lens screen; the app writes the traveller line itself).</summary>
    [SerializeField] private TMP_Text idleText;

    /// <summary>A value, a rule or the date held: "Pick a second thing.".</summary>
    [SerializeField] private TMP_Text holdText;

    /// <summary>Lets go of what is held (Esc too); none on the Lens screen.</summary>
    [SerializeField] private Button cancelButton;

    /// <summary>A match, a rule met, a date that holds, just logged (headline "Matching data").</summary>
    [SerializeField] private TMP_Text matchText;

    /// <summary>A difference, a rule broken, a date that fails, just logged (headline "Discrepancy").</summary>
    [SerializeField] private TMP_Text differText;

    /// <summary>A note: nothing logged (headline "No relation").</summary>
    [SerializeField] private TMP_Text infoText;

    /// <summary>What a value, a rule or the date held is: its key, where it is, what it reads; a rule, today or the Registry's no-entry line for the specials.</summary>
    private sealed class Held
    {
        public string Key;
        public string Title;
        public string Value;
        public TravelRuleSO Rule;
        public bool Today;
        public bool NoRecord;
    }

    private readonly FindingLog _log = new FindingLog();
    private readonly List<AppRow> _rows = new List<AppRow>();
    private Held _special;
    private CaseInstance _case;
    private string _linkA, _linkB, _linkLabel, _holdKey;
    private FindingLook _linkLook;

    /// <summary>True when the line's difference is only a hint (BUG-47b: amber and dashed; FindingShades), not a proof.</summary>
    private bool _linkHint;
    private string _clearA, _clearB;
    private bool _quiet;
    private string _hint = string.Empty;
    private bool _wired;

    /// <summary>Raised when the findings or what is held change (the findings column's width, the keys' regions).</summary>
    public event Action Changed;

    /// <summary>Raised with each finding newly logged in the findings column, before Changed (a logged difference's question on the traveller wheel; wave 5, lesson 3).</summary>
    public event Action<Finding> Logged;

    /// <summary>The case's findings.</summary>
    public FindingLog Log => _log;

    /// <summary>True while a value, a rule or the date is held (Esc lets go; the Holding region).</summary>
    public bool IsHolding => _special != null || (compare != null && compare.Holding);

    /// <summary>The key of what is held (a value, a rule or the date), or null: the desk draws its line from it to the pointer too (DeskInspect).</summary>
    public string HoldKey => _holdKey;

    /// <summary>Counts every change of the line shown (a new result, or the line taken away): the desk tells a click that made a result from one that moved on (DeskInspect).</summary>
    public int LineVersion { get; private set; }

    /// <summary>Takes the result's line away, the findings kept (the desk's inspect mode left, or the player moved on: Saleh 2026-10-06, "inspect mode thing stays after the result is made").</summary>
    public void ClearLine()
    {
        Wire();
        if (_linkA != null)
            ClearLink();
    }

    /// <summary>The two keys of the line shown (null when none), its look and its label: the desk draws the same line between them where they lie (DeskInspect; the desk-first redesign, item 11).</summary>
    public (string a, string b, FindingLook look, string label) Line => (_linkA, _linkB, _linkLook, _linkLabel);

    /// <summary>The status line's Cancel (the keys' Holding region).</summary>
    public Button CancelButton => cancelButton;

    /// <summary>The findings column (the keys' Findings region).</summary>
    public FindingsView Findings => findings;

    private void Awake() => Wire();

    private void OnDestroy()
    {
        if (!_wired || compare == null)
            return;
        compare.PicksChanged -= PicksChanged;
        compare.PairCompared -= Paired;
    }

    /// <summary>Listens to the compare, Cancel and the findings' clicks (once; the board is driven while the app's window may be closed).</summary>
    private void Wire()
    {
        if (_wired)
            return;
        _wired = true;
        if (compare != null)
        {
            compare.PicksChanged += PicksChanged;
            compare.PairCompared += Paired;
        }
        if (cancelButton != null)
            cancelButton.onClick.AddListener(Release);
        if (findings != null)
            findings.Clicked += Revisit;
        ShowStatus(FindingLook.Info, null);
    }

    /// <summary>A traveller is presented: the findings, the line and anything held go.</summary>
    public void BeginCase(CaseInstance inst)
    {
        Wire();
        _case = inst;
        Reset();
    }

    /// <summary>The traveller was decided at the desk: the same, until the next traveller.</summary>
    public void EndCase()
    {
        Wire();
        _case = null;
        Reset();
    }

    /// <summary>The idle status line's words: who is at the desk with the counters, or that the desk waits (InvestigationApp).</summary>
    public void SetIdleHint(string hint)
    {
        _hint = hint ?? string.Empty;
        if (idleText != null)
            idleText.text = _hint;
    }

    /// <summary>Lets go of what is held (Cancel, Esc).</summary>
    public void Release()
    {
        Wire();
        _special = null;
        _holdKey = null;
        if (compare != null && compare.Holding)
            Quietly(compare.Clear);
        if (lines != null)
            lines.Clear();
        ShowStatus(FindingLook.Info, null);
        Changed?.Invoke();
    }

    /// <summary>
    /// Rule <paramref name="index"/> of today's memo was clicked (RulesView):
    /// held against the value held, else held itself (clicked again: let go;
    /// another rule or the date held: nothing to compare).
    /// </summary>
    public void PickRule(int index, TravelRuleSO rule)
    {
        if (rule == null)
            return;
        PickSpecial(new Held { Key = EntryKeys.Rule(index), Title = UiText.Pc.Get("app.tab.rules"), Value = rule.Summary(TextSurface.Pc), Rule = rule });
    }

    /// <summary>The calendar's today (<paramref name="todayText"/>, as the papers print dates) was clicked (CalendarView): as a rule is.</summary>
    public void PickToday(string todayText)
    {
        PickSpecial(new Held { Key = EntryKeys.CalendarToday, Title = UiText.Pc.Get("app.tab.calendar"), Value = todayText ?? string.Empty, Today = true });
    }

    /// <summary>The Registry's "no entry" line for <paramref name="query"/> was clicked (RecordsView): as a rule is; held against a citizen or registry ID that is that number it logs "No record on file".</summary>
    public void PickNoRecord(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return;
        PickSpecial(new Held { Key = EntryKeys.NoRecord(query), Title = UiText.Pc.Get("app.tab.records"), Value = query.Trim(), NoRecord = true });
    }

    /// <summary>A rule, the date or the no-entry line clicked: judged against the value held, else held (see PickRule).</summary>
    private void PickSpecial(Held special)
    {
        Wire();
        if (compare != null && compare.Holding)
        {
            ComparePick value = compare.SideA;
            Quietly(compare.Clear);
            Judge(special, value);
            return;
        }
        if (_special != null)
        {
            Held first = _special;
            _special = null;
            if (first.Key == special.Key)
            {
                Release();
                return;
            }
            Record(FindingKind.NothingToCompare, first.Key, first.Title, first.Value, special.Key, special.Title, special.Value, first.Value, What(first), What(special), null);
            return;
        }
        if (compare != null && compare.Paired)
            Quietly(compare.Clear);
        _special = special;
        _holdKey = special.Key;
        ClearLink();
        ShowStatus(FindingLook.Info, special.NoRecord ? UiText.Pc.Format("status.holding", special.Value, special.Title)
                                   : special.Today ? UiText.Pc.Format("status.holdingToday", special.Value) : UiText.Pc.Format("status.holdingRule", special.Value), true);
        Changed?.Invoke();
    }

    /// <summary>The compare's picks changed: a first value held (against a held rule or the date: judged at once), or let go.</summary>
    private void PicksChanged()
    {
        if (_quiet || compare == null)
            return;
        if (compare.Holding)
        {
            ComparePick a = compare.SideA;
            if (_special != null)
            {
                Held special = _special;
                _special = null;
                Quietly(compare.Clear);
                Judge(special, a);
                return;
            }
            _holdKey = a.Key;
            ClearLink();
            ShowStatus(FindingLook.Info, UiText.Pc.Format("status.holding", a.Shown, a.Label), true);
            Changed?.Invoke();
            return;
        }
        if (compare.Paired)
            return; // Paired says what the pair means
        if (_holdKey != null && _special == null)
        {
            _holdKey = null;
            if (_linkA == null && lines != null)
                lines.Clear();
            ShowStatus(FindingLook.Info, null);
            Changed?.Invoke();
        }
    }

    /// <summary>Two values compared: what they mean (DiscrepancyLog.Prove, then FindingRules.Classify), drawn and, when it means something, logged, titled by the statement's detail (a paper's, an answer's, the face; a book row, a seal of the Seal Register or a record row only when both are); the compare is let go at the end of the frame.</summary>
    private void Paired(CompareEvidence ea, CompareEvidence eb)
    {
        ComparePick a = compare.SideA, b = compare.SideB;
        _holdKey = null;
        string nation = _case != null && _case.claimedNation != null ? _case.claimedNation.id : null;
        string era = _case != null && _case.claimedEra != null ? _case.claimedEra.id : null;
        string traveller = _case != null ? _case.visitorGivenName : null;
        Discrepancy proof = _case != null ? DiscrepancyLog.Prove(ea, eb, nation, era, traveller) : null;
        FindingKind kind = FindingRules.Classify(ea, eb, proof, nation, era, traveller);
        string subject = FindingsView.What((IsTruth(ea) && !IsTruth(eb) ? b : a).Label);
        Record(kind, a.Key, a.Label, a.Shown, b.Key, b.Label, b.Shown, subject, FindingsView.What(a.Label), FindingsView.What(b.Label), proof, ea.category);
        _clearA = a.Key;
        _clearB = b.Key;
    }

    /// <summary>A rule or the date held against a value: RuleChecks or AgainstToday, drawn and logged as a pair is (the special first).</summary>
    private void Judge(Held special, ComparePick value)
    {
        CompareEvidence e = value.Evidence;
        if (special.NoRecord)
        {
            // The Registry found no record of the number: a citizen or registry ID that is that number is the difference; any other value has nothing to do with it.
            bool same = e.category == ClueCategory.CitizenId && Values.Match(e.value, special.Value);
            Record(same ? FindingKind.NoRecord : FindingKind.NothingToCompare, special.Key, special.Title, special.Value, value.Key, value.Label, value.Shown, special.Value,
                   What(special), FindingsView.What(value.Label), null, e.category);
            return;
        }
        FindingKind kind;
        if (special.Today)
            kind = _case != null && _case.facts != null && _case.facts.Today.HasValue
                ? FindingRules.AgainstToday(e.category, e.value, _case.facts.Today.Value)
                : FindingKind.DifferentDetails;
        else
            kind = FindingRules.Of(RuleChecks.Check(special.Rule.Directive, e.category, e.value, _case != null ? _case.facts : null,
                                                    _case != null && _case.claimedNation != null ? _case.claimedNation.id : null,
                                                    _case != null && _case.claimedEra != null ? _case.claimedEra.id : null));
        string subject = special.Today ? FindingsView.What(value.Label) : special.Value;
        Record(kind, special.Key, special.Title, special.Value, value.Key, value.Label, value.Shown, subject, What(special), FindingsView.What(value.Label), null, e.category);
        if (compare != null)
        {
            string against = special.Today ? UiText.Pc.Format("compare.today", special.Value) : UiText.Pc.Get("compare.rule");
            FindingLook look = FindingRules.Look(kind);
            string note = look == FindingLook.Info ? UiText.Pc.Format("finding.note." + kind, What(special), FindingsView.What(value.Label)) : null;
            compare.ShowResult(CompareReadout.Line(look, UiText.Pc.Get("compare.pair"), UiText.Pc.Get(CompareReadout.MatchKey(kind)), UiText.Pc.Get(CompareReadout.MismatchKey(kind)), note, value.Shown, against), look); // the office readout, as a pair's
        }
    }

    /// <summary>
    /// A paper flagged missing that the traveller, asked for it, does not
    /// carry (the desk-first redesign, item 7): logged as a difference
    /// ("Entry Ticket missing", FindingKind.PaperMissing; it can be cited
    /// for Deny), once per case; no line is drawn (there is no value).
    /// </summary>
    public void LogMissing(FormRequest request)
    {
        if (request == null)
            return;
        Wire();
        var finding = new Finding(FindingKind.PaperMissing, MissingKey(request.Id), string.Empty, request.Label, string.Empty, string.Empty, string.Empty,
                                  request.Label, null);
        if (!_log.Add(finding))
            return;
        ShowStatus(FindingLook.Differ, UiText.Pc.Format("status.logged", FindingsView.Title(finding)));
        if (findings != null)
            findings.Show(_log);
        Logged?.Invoke(finding);
        Changed?.Invoke();
    }

    /// <summary>A missing paper's finding key ("missing:TC-230"): no row has it, so a revisit opens nothing.</summary>
    private static string MissingKey(string requestId) => InterviewUnlocks.Missing(requestId);

    /// <summary>True for a truth source: a book row (a Seal Register seal too) or a record row.</summary>
    private static bool IsTruth(CompareEvidence e) => e.kind == EvidenceKind.ReferenceEntry || e.kind == EvidenceKind.RecordField;

    /// <summary>What a held rule or the date is, in a note ("Today's date", "The rule").</summary>
    private static string What(Held special) => special.NoRecord ? special.Title : UiText.Pc.Get(special.Today ? "finding.what.today" : "finding.what.rule");

    /// <summary>A result: the line between the two values, the status line (a note names <paramref name="whatA"/> and <paramref name="whatB"/>) and, for a logged kind, the findings, titled by <paramref name="subject"/> (a pair already logged is only shown again); <paramref name="proof"/> is the deviation the pair proved, or null.</summary>
    private void Record(FindingKind kind, string keyA, string titleA, string valueA, string keyB, string titleB, string valueB, string subject, string whatA,
                        string whatB, Discrepancy proof, ClueCategory? category = null)
    {
        var finding = new Finding(kind, keyA, keyB, titleA, valueA, titleB, valueB, subject, proof, category);
        FindingLook look = FindingRules.Look(kind);
        bool hint = FindingShades.Of(kind, finding.Proof) == FindingShade.Hint;
        _holdKey = null;
        Link(keyA, keyB, look, hint);
        if (!FindingRules.IsLogged(kind))
            ShowStatus(FindingLook.Info, UiText.Pc.Format("finding.note." + kind, whatA, whatB));
        else if (!_log.Add(finding))
            ShowStatus(look, UiText.Pc.Get("status.already"));
        else
        {
            ShowStatus(look, UiText.Pc.Format(finding.Proof ? "status.evidence" : "status.logged", FindingsView.Title(finding)));
            if (findings != null)
                findings.Show(_log);
            Logged?.Invoke(finding);
        }
        Changed?.Invoke();
    }

    /// <summary>A finding clicked in the column: its two documents opened (the first value's on the left, the second's on the right) and its line shown again.</summary>
    private void Revisit(Finding finding)
    {
        if (finding == null || app == null)
            return;
        app.OpenPair(Target(finding.KeyA), Target(finding.KeyB));
        bool hint = FindingShades.Of(finding.Kind, finding.Proof) == FindingShade.Hint;
        Link(finding.KeyA, finding.KeyB, FindingRules.Look(finding.Kind), hint);
        ShowStatus(FindingRules.Look(finding.Kind), UiText.Pc.Format("status.shown", FindingsView.Title(finding)));
    }

    /// <summary>Where a value's key is read: its paper, record, book row or line (SmartLinks.ForKey), a rule's memo, the calendar.</summary>
    private LinkTarget Target(string key)
    {
        if (key == EntryKeys.CalendarToday)
            return LinkTarget.ToTab(AppTab.Calendar);
        if (EntryKeys.TryRule(key, out _))
            return LinkTarget.ToTab(AppTab.Rules);
        return app.LinkFor(key);
    }

    /// <summary>The line between two keys, redrawn each frame as their rows move; it has no label (the answer plate says the answer; the desk's line has none either).</summary>
    private void Link(string keyA, string keyB, FindingLook look, bool hint = false)
    {
        _linkA = keyA;
        _linkB = keyB;
        _linkLook = look;
        _linkHint = hint;
        _linkLabel = string.Empty;
        LineVersion++;
        DrawLine();
    }

    /// <summary>No line.</summary>
    private void ClearLink()
    {
        _linkA = _linkB = null;
        LineVersion++;
        if (lines != null)
            lines.Clear();
    }

    /// <summary>Everything goes: the findings, what is held, the compare's picks and the office strip's kept line (item 14: it stays until the stamp), the line, the status line back to the hint.</summary>
    private void Reset()
    {
        _log.Clear();
        _special = null;
        _holdKey = null;
        _clearA = _clearB = null;
        if (compare != null)
            Quietly(compare.Clear);
        ClearLink();
        if (findings != null)
            findings.Show(_log);
        ShowStatus(FindingLook.Info, null);
        Changed?.Invoke();
    }

    /// <summary>After a pair (every listener has read the sides): the compare is let go, so the next click holds anew; the rows keep their line.</summary>
    private void LateUpdate()
    {
        if (_clearA != null && compare != null && compare.Paired && compare.SideA.Key == _clearA && compare.SideB.Key == _clearB)
            Quietly(compare.Release);
        _clearA = _clearB = null;
        DrawLine();
    }

    /// <summary>The line: the held value's box and the dashed line to the pointer, or the two compared values' boxes joined, found by key in the showing panes.</summary>
    private void DrawLine()
    {
        if (lines == null)
            return;
        if (_holdKey != null)
            lines.ShowHold(Row(_holdKey, ref _foundA));
        else if (_linkA != null)
            lines.ShowLink(Row(_linkA, ref _foundA), Row(_linkB, ref _foundB), _linkLook, _linkLabel, _linkHint);
    }

    /// <summary>The rows last found for the line's two keys (BUG-65j: found again only when one went, was hidden or now shows another key, not twice every frame).</summary>
    private AppRow _foundA, _foundB;

    /// <summary>The box of the row with <paramref name="key"/> in a showing pane, or null; <paramref name="found"/> keeps it while it still shows that key.</summary>
    private RectTransform Row(string key, ref AppRow found)
    {
        if (found != null && found.isActiveAndEnabled && found.Key == key && app != null && app.IsShowing)
            return (RectTransform)found.transform;
        RectTransform box = app != null ? app.FindRow(key, _rows) : null;
        found = box != null ? box.GetComponent<AppRow>() : null;
        return box;
    }

    /// <summary>Runs a compare change without hearing it back.</summary>
    private void Quietly(Action change)
    {
        _quiet = true;
        try
        {
            change();
        }
        finally
        {
            _quiet = false;
        }
    }

    /// <summary>The answer plate: the plate of <paramref name="look"/> with <paramref name="line"/> (null: the idle words, none on the Lens screen), or the holding plate, which says only to pick a second thing.</summary>
    private void ShowStatus(FindingLook look, string line, bool holding = false)
    {
        bool idle = line == null && !holding;
        Set(idleText, idle, _hint);
        Set(holdText, holding, UiText.Pc.Get("lens.pick.second"));
        Set(matchText, !idle && !holding && look == FindingLook.Match, line);
        Set(differText, !idle && !holding && look == FindingLook.Differ, line);
        Set(infoText, !idle && !holding && look == FindingLook.Info, line);
    }

    /// <summary>One plate (the text's parent) on or off with its line.</summary>
    private static void Set(TMP_Text text, bool on, string line)
    {
        if (text == null)
            return;
        GameObject plate = text.transform.parent.gameObject;
        if (plate.activeSelf != on)
            plate.SetActive(on);
        if (on)
            text.text = line ?? string.Empty;
    }
}
