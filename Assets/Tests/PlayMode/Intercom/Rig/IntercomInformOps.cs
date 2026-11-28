#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The rig ops of intercom_inform (night 2026-11-13, audit desk-interaction-02, D5: "when you catch a mistake you should
/// inform the traveller"). The intercom is clicked with the virtual mouse (the scenario's click op on Intercom), each
/// ring pill is pressed with it, and the ops read what the ring shows. The real compare picks of day 1 (case 2 of seed
/// 12345: the face against the photo) log a difference that is not askable, so no tell entry comes. RIG HELP, said in the
/// report, on day 1 and day 12: <c>informLog</c> raises the workbench's Logged event with a proved deviation, the call the
/// compare's log makes. A real askable difference comes by two real compare picks: <c>informSeek</c> finds a pair of boxes
/// of two of the traveller's papers that contradict (the cross proof), <c>informPickPair</c> presses each box.
/// <list type="bullet">
/// <item><c>informSeek</c> (name, n = the most cases to skip): keeps the traveller whose papers on the counter hold a contradicting pair of boxes (PaperChecks.Contradict, one box a tell); a traveller without one is decided by the cheat menu (RIG HELP) and the next awaited.</item>
/// <item><c>informBring</c> (name, n = side 0 or 1, x and y = the release as shares of the screen, y from the top): in the office view presses the paper of that side on the counter and drags it onto the mat.</item>
/// <item><c>informPickPair</c> (name, n = 0 or 1, the side of the kept pair): in inspect mode the pointer goes onto that paper, waits for its lift and presses the box; the second press pairs them and the compare logs the difference.</item>
/// <item><c>informRead</c> (name, text "has" or "none"): the wheel is open; lists the ring's pills with their cap heights in
/// the report and asserts the hub shows (has) or does not show (none) the tell entry; with has, the tell entry's cap height is at least n px (default 11).</item>
/// <item><c>informOpen</c> (name, text = the categories expected, newest first, comma separated, or "kept" for the category of the pair informSeek kept): presses the tell entry and asserts the options, their cap heights (still {name}_options) and that every option's text lies inside its plate.</item>
/// <item><c>informPick</c> (name): presses the first option and asserts the desk's lines and the traveller's answer came and the traveller still stands at the desk.</item>
/// <item><c>informBack</c> (name): presses "&lt; Back" in the ring's centre, to the hub.</item>
/// <item><c>informLog</c> (name, text = categories, comma separated, each "Category" or "Category=value"): logs one difference per category, in order.</item>
/// </list>
/// </summary>
public static class IntercomInformOps
{
    private const string Owner = "INTERCOM-INFORM";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("informRead", Read);
        QaRunner.RegisterOp("informOpen", Open);
        QaRunner.RegisterOp("informPick", Pick);
        QaRunner.RegisterOp("informLog", Log);
        QaRunner.RegisterOp("informBack", Back);
        QaRunner.RegisterOp("informSeek", SeekOp);
        QaRunner.RegisterOp("informBring", BringOp);
        QaRunner.RegisterOp("informPickPair", PickPairOp);
    }

    private static string Name(QaStep s) => QaRunner.Safe(string.IsNullOrEmpty(s.name) ? "step" : s.name);

    private static void Rep(QaRunner r, string line) => File.AppendAllText(Path.Combine(r.OutDir, "intercom_report.txt"), line + "\n");

    private static IEnumerator Secs(float seconds)
    {
        for (float end = Time.unscaledTime + seconds; Time.unscaledTime < end;)
            yield return null;
    }

    /// <summary>The ring's pills that take a click, in ring order, with their label and cap height in screen px.</summary>
    private static List<(Button button, string label, float cap)> Pills(TravellerWheel wheel)
    {
        var pills = new List<(Button, string, float)>();
        if (wheel == null || !(QaGame.Field(wheel, "layout") is Component layout))
            return pills;
        foreach (Transform child in layout.transform)
            if (child.gameObject.activeInHierarchy && child.TryGetComponent(out Button b) && b.interactable)
            {
                TMP_Text text = b.GetComponentInChildren<TMP_Text>(true);
                pills.Add((b, text != null ? text.text : string.Empty, text != null ? CapPixels(text) : 0f));
            }
        return pills;
    }

    /// <summary>The cap height of <paramref name="text"/> on the screen, in px (its font's cap line at its size, through the canvas).</summary>
    private static float CapPixels(TMP_Text text)
    {
        UnityEngine.TextCore.FaceInfo face = text.font.faceInfo;
        Canvas canvas = text.canvas;
        if (face.pointSize <= 0f || canvas == null)
            return 0f;
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        float capLocal = face.capLine / face.pointSize * text.fontSize;
        Transform t = text.transform;
        Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, t.position);
        Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, t.TransformPoint(new Vector3(0f, capLocal, 0f)));
        return Vector2.Distance(a, b);
    }

    /// <summary>An option pill's text set-up as drawn: the pill's and the label's rect, wrapping, overflow, size, auto-size and lines (reference px).</summary>
    private static string State(Button b)
    {
        TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
        Rect pill = ((RectTransform)b.transform).rect;
        return t == null ? "no label" : $"pill {pill.width:0}x{pill.height:0}, label {t.rectTransform.rect.width:0}x{t.rectTransform.rect.height:0}, wrap {t.textWrappingMode}, overflow {t.overflowMode}, size {t.fontSize:0.#}, auto {t.enableAutoSizing}, lines {t.textInfo.lineCount}, whole {Whole(t)}";
    }

    /// <summary>True when the drawn text lies inside its label's rect (1 px slack): nothing spills past the plate or is cut.</summary>
    private static bool Whole(TMP_Text t)
    {
        Bounds b = t.textBounds;
        Rect r = t.rectTransform.rect;
        return b.min.x >= r.xMin - 1f && b.max.x <= r.xMax + 1f && b.min.y >= r.yMin - 1f && b.max.y <= r.yMax + 1f;
    }

    private static int Said(TravellerWheel wheel) => QaGame.Field(wheel, "_said") is System.Collections.ICollection c ? c.Count : 0;

    private static IEnumerator Read(QaRunner r, QaStep s)
    {
        string name = Name(s);
        TravellerWheel wheel = QaGame.Find<TravellerWheel>();
        yield return Secs(0.8f); // the pills fly out
        List<(Button button, string label, float cap)> pills = Pills(wheel);
        string tell = TellLabel();
        bool open = wheel != null && wheel.IsOpen;
        bool has = pills.Any(p => p.label == tell);
        bool wantHas = string.Equals(s.text, "has", StringComparison.OrdinalIgnoreCase);
        float floor = s.n > 0 ? s.n : 11f;
        float least = pills.Where(p => p.label == tell).Select(p => p.cap).DefaultIfEmpty(0f).Min(); // the tell entry only: another authored pill (a long dialog label) may shrink below the floor, a finding of its own
        Rep(r, $"== {name} at {Screen.width}x{Screen.height}: wheel {(open ? "open" : "SHUT")}; hub: {string.Join(" | ", pills.Select(p => $"'{p.label}' cap {p.cap:0.0} px ({State(p.button)})"))}");
        r.Assert($"inform.{name}.open", Owner, open, open ? "the wheel is open" : "the intercom's click opened no wheel", "the scenario's click on Intercom came first");
        r.Assert($"inform.{name}.entry", Owner, has == wantHas, $"tell entry '{tell}' {(has ? "shown" : "not shown")} among {pills.Count} pills", wantHas ? "a difference is logged: the hub offers it" : "no difference logged: the hub does not offer it");
        if (wantHas)
            r.Assert($"inform.{name}.cap", Owner, least >= floor, $"least cap height {least:0.0} px (floor {floor:0})", $"at {Screen.width}x{Screen.height}");
    }

    private static string TellLabel()
    {
        ContentLibrarySO lib = RunManager.HasInstance ? RunManager.Instance.Library : null;
        return lib != null && lib.Interview != null && lib.Interview.confront != null ? lib.Interview.confront.informLabel : "Tell them >";
    }

    private static IEnumerator Open(QaRunner r, QaStep s)
    {
        string name = Name(s);
        TravellerWheel wheel = QaGame.Find<TravellerWheel>();
        string tell = TellLabel();
        (Button button, string label, float cap) entry = Pills(wheel).FirstOrDefault(p => p.label == tell);
        if (entry.button == null || !(QaGame.ScreenPoint(entry.button.gameObject) is Vector2 at))
        {
            r.Assert($"inform.{name}.pressed", Owner, false, "no tell entry on the ring to press", string.Empty);
            yield break;
        }
        yield return r.Input.Play(QaPaths.Click(at));
        yield return null; // the frame after SetActions
        Rep(r, $"== {name}: one frame after the tell entry: {string.Join(" | ", Pills(wheel).Select(p => State(p.button)))}");
        yield return Secs(0.9f);
        List<(Button button, string label, float cap)> options = Pills(wheel);
        string[] want = (string.Equals(s.text, "kept", StringComparison.OrdinalIgnoreCase) ? _a.label : s.text ?? string.Empty).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(c => UiText.Category((ClueCategory)Enum.Parse(typeof(ClueCategory), c.Trim()))).ToArray();
        bool order = options.Count == want.Length;
        for (int i = 0; order && i < want.Length; i++)
            order = options[i].label.StartsWith(want[i] + ":", StringComparison.Ordinal);
        float least = options.Count > 0 ? options.Min(p => p.cap) : 0f;
        Rep(r, $"== {name} at {Screen.width}x{Screen.height}: after the tell entry: {string.Join(" | ", options.Select(p => $"'{p.label}' cap {p.cap:0.0} px ({State(p.button)})"))}; wanted, newest first: {string.Join(", ", want)}");
        bool whole = options.All(p => Whole(p.button.GetComponentInChildren<TMP_Text>(true)));
        r.Assert($"inform.{name}.whole", Owner, options.Count > 0 && whole, whole ? "every option's text lies inside its plate" : "an option's text spills past its plate (cut)", "a long value wraps on its pill, never cut");
        r.Assert($"inform.{name}.options", Owner, order, $"{options.Count} options: {string.Join(" | ", options.Select(p => p.label))}", $"wanted {want.Length} (at most 3), newest first: {string.Join(", ", want)}");
        r.Assert($"inform.{name}.cap", Owner, options.Count > 0 && least >= 11f, $"least cap height {least:0.0} px (floor 11)", $"at {Screen.width}x{Screen.height}");
        r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"{name}_options_{Screen.width}x{Screen.height}.png"));
        yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
    }

    private static IEnumerator Pick(QaRunner r, QaStep s)
    {
        string name = Name(s);
        TravellerWheel wheel = QaGame.Find<TravellerWheel>();
        List<(Button button, string label, float cap)> options = Pills(wheel);
        if (options.Count == 0 || !(QaGame.ScreenPoint(options[0].button.gameObject) is Vector2 at))
        {
            r.Assert($"inform.{name}.pressed", Owner, false, "no option on the ring to press", string.Empty);
            yield break;
        }
        int before = Said(wheel);
        string label = options[0].label;
        yield return r.Input.Play(QaPaths.Click(at));
        yield return Secs(2.5f); // the desk's lines and the traveller's answer reach the bubble
        var said = QaGame.Field(wheel, "_said") as List<DialogLine>;
        List<DialogLine> added = said != null ? said.Skip(before).ToList() : new List<DialogLine>();
        DialogLine answer = added.LastOrDefault(l => l.Speaker == DialogSpeaker.Traveller);
        bool desk = added.Count > 0; // the bubble holds the traveller's lines only; the desk's own lines go to the transcript (tested: ConfrontationsTests)
        bool still = QaGame.TravellerAtDesk();
        Rep(r, $"== {name}: pressed '{label}'; lines said: {string.Join(" / ", added.Select(l => (l.Speaker == DialogSpeaker.Desk ? "desk: " : "traveller: ") + l.Text))}; bubble now: '{(wheel.CurrentLine != null ? wheel.CurrentLine.Text : "none")}'");
        r.Assert($"inform.{name}.spoke", Owner, desk, $"{added.Count} line(s) reached the bubble", "the choice made the traveller speak");
        r.Assert($"inform.{name}.answer", Owner, answer != null && !string.IsNullOrWhiteSpace(answer.Text) && !answer.Text.Contains("{"), answer != null ? $"the traveller answers: '{answer.Text}'" : "no traveller answer", "the traveller answers in their voice, the answer a hint and never evidence");
        r.Assert($"inform.{name}.noVerdict", Owner, still && answer != null && !answer.IsAnswer, $"traveller at the desk {still}; the answer is {(answer != null && answer.IsAnswer ? "evidence" : "no evidence")}", "telling decides nothing and proves nothing");
        r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"{name}_{Screen.width}x{Screen.height}.png"));
        yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
    }

    private static IEnumerator Back(QaRunner r, QaStep s)
    {
        TravellerWheel wheel = QaGame.Find<TravellerWheel>();
        Button back = QaGame.Field(wheel, "centreSlot") is RectTransform slot ? slot.GetComponentsInChildren<Button>(false).FirstOrDefault() : null;
        if (back == null || !(QaGame.ScreenPoint(back.gameObject) is Vector2 at))
        {
            r.Assert($"inform.{Name(s)}.back", Owner, false, "no Back button in the ring's centre", string.Empty);
            yield break;
        }
        yield return r.Input.Play(QaPaths.Click(at));
        yield return Secs(0.9f);
        r.Assert($"inform.{Name(s)}.back", Owner, true, "Back pressed", string.Empty);
    }

    /// <summary>The pair informSeek kept: paper index, box slot and category of each side.</summary>
    private static (int doc, int slot, string label) _a, _b;

    private static List<DeskDocument> Papers() =>
        UnityEngine.Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude).Where(p => p.isActiveAndEnabled && p.Sheet != null).OrderBy(p => p.Index).ToList();

    /// <summary>The traveller at the desk now (the investigation UI's current case), or null.</summary>
    private static CaseInstance Current() => QaGame.Field(QaGame.Find<InvestigationUIController>(), "_currentCase") as CaseInstance;

    /// <summary>
    /// informSeek (name, n = the most cases to decide): the traveller at the desk is kept when two of their papers on the
    /// counter hold a contradicting pair of boxes (one a tell), else the case is decided by the cheat menu's "Decide correctly"
    /// (RIG HELP: skipping a traveller who has nothing to tell; the pair itself is found by the papers' boxes alone) and the next
    /// traveller is awaited. Keeps the pair for informPickPair.
    /// </summary>
    private static IEnumerator SeekOp(QaRunner r, QaStep s)
    {
        string name = Name(s);
        int most = s.n > 0 ? s.n : 30, skipped = 0;
        for (; skipped <= most; skipped++)
        {
            CaseInstance inst = Current();
            yield return QaGame.Frames(20); // the papers reach the counter
            if (inst != null && FindPair(r, name, Papers(), out _a, out _b))
            {
                Rep(r, $"== {name}: kept case {inst.caseIndex} {inst.visitorDisplayName} ({inst.kind}) after {skipped} skipped: liar {inst.IsLiar}, lie {inst.lie}");
                r.Assert($"inform.{name}.pair", Owner, true, $"case {inst.caseIndex} {inst.visitorDisplayName}: paper {_a.doc} against paper {_b.doc} on {_a.label}", "a cross mismatch between two papers is a real askable difference");
                yield break;
            }
            Rep(r, $"== {name}: case {(inst != null ? inst.caseIndex + " " + inst.visitorDisplayName : "none")} has no pair on the counter; decided by the cheat (RIG HELP)");
            GameManager game = QaGame.Find<GameManager>();
            game.CheatDecideCorrectly();
            float end = Time.unscaledTime + 90f;
            while (Time.unscaledTime < end && !(Current() != null && Current() != inst && QaGame.TravellerAtDesk()))
                yield return null;
        }
        r.Assert($"inform.{name}.pair", Owner, false, $"no traveller of the first {most} holds a pair on the counter", "the day's queue has no cross liar whose papers arrive");
    }

    private static bool FindPair(QaRunner r, string name, List<DeskDocument> papers, out (int doc, int slot, string label) a, out (int doc, int slot, string label) b)
    {
        a = b = default;
        bool found = false;
        foreach (DeskDocument pa in papers)
            for (int i = 0; i < pa.SlotCount; i++)
                foreach (DeskDocument pb in papers.Where(p => p.Index > pa.Index))
                    for (int j = 0; j < pb.SlotCount; j++)
                    {
                        DocumentField fa = pa.FieldAt(i).Field, fb = pb.FieldAt(j).Field;
                        if (!PaperChecks.Contradict(fa.category, fa.value, fb.category, fb.value) || !(fa.isAnachronism || fb.isAnachronism))
                            continue;
                        Rep(r, $"== {name}: pair paper {pa.Index} {pa.name} box {i} {fa.category}='{fa.value}' (tell {fa.isAnachronism}) vs paper {pb.Index} {pb.name} box {j} '{fb.value}' (tell {fb.isAnachronism}); zones {pa.Zone}, {pb.Zone}");
                        if (!found)
                        {
                            a = (pa.Index, i, fa.category.ToString());
                            b = (pb.Index, j, fb.category.ToString());
                            found = true;
                        }
                    }
        return found;
    }

    /// <summary>informBring (name, n = 0 or 1 the side of the kept pair, x and y = the release as a share of the screen, y from the top): the office view; the paper is pressed on the counter and dragged onto the mat by the virtual mouse, and rests where it is let go.</summary>
    private static IEnumerator BringOp(QaRunner r, QaStep s)
    {
        string name = Name(s);
        (int doc, int slot, string label) side = s.n == 0 ? _a : _b;
        string id = $"inform.{name}.bring{s.n}";
        DeskView view = QaGame.Find<DeskView>();
        if (view != null && view.IsOn)
            view.Return();
        yield return QaGame.UntilCameraStill(10f);
        DeskDocument paper = Papers().FirstOrDefault(p => p.Index == side.doc);
        Rect? rect = paper != null ? QaGame.ScreenRect(paper.Sheet.gameObject) : null;
        Vector2 from = default;
        bool ok = false;
        for (int k = 0; rect.HasValue && k < 25 && !ok; k++)
        {
            Rect rr = rect.Value;
            Vector2 q = new Vector2(Mathf.Lerp(rr.xMin, rr.xMax, 0.1f + 0.2f * (k % 5)), Mathf.Lerp(rr.yMin, rr.yMax, 0.1f + 0.2f * (k / 5)));
            GameObject hit = q.x >= 0f && q.y >= 0f && q.x <= Screen.width && q.y <= Screen.height ? QaGame.TopAt(q) : null;
            if (hit != null && hit.transform.IsChildOf(paper.transform))
            {
                from = q;
                ok = true;
            }
        }
        if (!ok)
        {
            r.Assert(id, Owner, false, $"no point of paper {side.doc} can be pressed on the counter", paper != null ? paper.Zone.ToString() : "no such paper");
            yield break;
        }
        var to = new Vector2(Mathf.Clamp(s.x, 0.05f, 0.95f) * Screen.width, (1f - Mathf.Clamp(s.y, 0.05f, 0.95f)) * Screen.height);
        yield return r.Input.Play(QaPaths.Drag(QaPathKind.Plain, from, to, new Vector2(Screen.width, Screen.height)));
        yield return Secs(2f);
        r.Assert(id, Owner, paper.Zone == DeskZone.Desk, $"paper {side.doc} lies in zone {paper.Zone} after the drag", $"pressed at ({from.x:0},{from.y:0}), released at ({to.x:0},{to.y:0})");
        r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"{name}_{Screen.width}x{Screen.height}.png"));
        yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
    }

    private static IEnumerator PickPairOp(QaRunner r, QaStep s)
    {
        string name = Name(s);
        (int doc, int slot, string label) side = s.n == 0 ? _a : _b;
        string id = $"inform.{name}.pick{s.n}";
        DeskDocument paper = Papers().FirstOrDefault(p => p.Index == side.doc);
        Camera cam = QaGame.PointerCamera();
        if (paper == null || paper.Zone != DeskZone.Desk || cam == null)
        {
            r.Assert(id, Owner, false, $"paper {side.doc} is not on the desk", paper != null ? paper.Zone.ToString() : "no paper");
            yield break;
        }
        DeskView view = QaGame.Find<DeskView>();
        if (view != null && !view.IsOn)
        {
            yield return DocLookOps.DeskViewClickOp(r, new QaStep { op = "deskViewClick", text = "mat", name = "inform" + name });
            yield return QaGame.Until(() => view.IsOn, 3f, "the desk view");
            yield return Secs(1.2f);
            yield return QaGame.UntilCameraStill(8f);
        }
        // the pointer leaves every paper, so none stays lifted, then goes onto this one
        yield return r.Input.MoveTo(new Vector2(Screen.width * 0.5f, Screen.height * 0.03f), 8);
        foreach (DeskDocument p in Papers())
            for (float end = Time.unscaledTime + 2f; Time.unscaledTime < end && (float)QaGame.Field(p, "_readNow") > 0f;)
                yield return null;
        Rect? rect = QaGame.ScreenRect(paper.Sheet.gameObject);
        Vector2 on = default;
        bool ok = false;
        for (int k = 0; rect.HasValue && k < 25 && !ok; k++)
        {
            int i = (k + 12) % 25;
            Rect rr = rect.Value;
            Vector2 q = new Vector2(Mathf.Lerp(rr.xMin, rr.xMax, 0.1f + 0.2f * (i % 5)), Mathf.Lerp(rr.yMin, rr.yMax, 0.1f + 0.2f * (i / 5)));
            if (q.x < 0f || q.y < Screen.height * 0.12f || q.x > Screen.width || q.y > Screen.height)
                continue;
            GameObject hit = QaGame.TopAt(q);
            if (hit != null && hit.transform.IsChildOf(paper.transform))
            {
                on = q;
                ok = true;
            }
        }
        if (!ok)
        {
            r.Assert(id, Owner, false, $"no point of paper {side.doc} can be pressed", "covered by another paper");
            yield break;
        }
        yield return r.Input.MoveTo(on, 8);
        for (float end = Time.unscaledTime + 3f; Time.unscaledTime < end && (float)QaGame.Field(paper, "_readNow") < 1f;)
            yield return null;
        yield return Secs(0.3f);
        Transform box = paper.Sheet.GetComponentsInChildren<Transform>(false).FirstOrDefault(t => t.name == $"Slot_{side.slot}");
        if (box == null)
        {
            r.Assert(id, Owner, false, $"no quad Slot_{side.slot} on paper {side.doc}", string.Empty);
            yield break;
        }
        Vector3 sp = cam.WorldToScreenPoint(box.position);
        Vector2 at = new Vector2(sp.x, sp.y);
        GameObject top = QaGame.TopAt(at);
        bool met = top != null && top.transform.IsChildOf(paper.transform);
        yield return r.Input.Play(QaPaths.Click(at));
        yield return Secs(0.6f);
        CompareController compare = QaGame.Find<CompareController>();
        GameObject bar = compare != null ? QaGame.Field(compare, "officeBar") as GameObject : null;
        TMP_Text strip = compare != null ? QaGame.Field(compare, "officeText") as TMP_Text : null;
        string line = bar != null && bar.activeInHierarchy && strip != null ? strip.text : string.Empty;
        Rep(r, $"== {name}: pressed box {side.slot} ({side.label}) of paper {side.doc} at ({at.x:0},{at.y:0}), the press met the paper {met}; compare {(compare != null ? (compare.Holding ? "holding" : compare.Paired ? "paired" : "empty") : "none")}; strip '{line}'");
        r.Assert(id, Owner, met && compare != null && (compare.Holding || compare.Paired || line.Length > 0), $"{side.label} box of paper {side.doc} pressed, the press met the paper {met}", "a real press in inspect mode holds the value");
        r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"{name}_picked_{Screen.width}x{Screen.height}.png"));
        yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
    }

    private static IEnumerator Log(QaRunner r, QaStep s)
    {
        string name = Name(s);
        MatchBoard board = QaGame.Find<MatchBoard>();
        DeskDocument paper = UnityEngine.Object.FindObjectsByType<DeskDocument>().Where(p => p.isActiveAndEnabled).OrderBy(p => p.Index).FirstOrDefault();
        FieldInfo logged = typeof(MatchBoard).GetField("Logged", BindingFlags.NonPublic | BindingFlags.Instance);
        var handler = board != null && logged != null ? logged.GetValue(board) as Action<Finding> : null;
        if (handler == null)
        {
            r.Assert($"inform.{name}.logged", Owner, false, board == null ? "no MatchBoard" : "nobody listens to Logged", "the interview presenter listens through InvestigationUIController");
            yield break;
        }
        int n = 0;
        foreach (string c in (s.text ?? string.Empty).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string[] part = c.Split(new[] { '=' }, 2);
            var category = (ClueCategory)Enum.Parse(typeof(ClueCategory), part[0].Trim());
            var proof = new Discrepancy
            {
                category = category, documentValue = part.Length > 1 ? part[1].Trim() : "Sample" + (n + 1), expectedValue = "Book" + (++n), provedBy = DiscrepancyProof.ClaimMismatch,
                source = EvidenceKind.DocumentField, statementDocument = paper != null ? paper.Index : 0
            };
            handler(new Finding(FindingKind.Differs, "a" + n, "b" + n, "Paper", proof.documentValue, "Book", proof.expectedValue, UiText.Category(category), proof, category));
            yield return QaGame.Frames(3);
        }
        Rep(r, $"== {name}: RIG HELP, logged {n} difference(s) ({s.text}) by raising the workbench's Logged event");
        r.Assert($"inform.{name}.logged", Owner, n > 0, $"{n} difference(s) logged", "RIG HELP: raised the board's Logged event with a proved deviation");
    }
}
#endif
