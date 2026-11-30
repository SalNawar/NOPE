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
/// compare's log makes.
/// <list type="bullet">
/// <item><c>informRead</c> (name, text "has" or "none"): the wheel is open; lists the ring's pills with their cap heights in
/// the report and asserts the hub shows (has) or does not show (none) the tell entry; with has, the tell entry's cap height is at least n px (default 11).</item>
/// <item><c>informOpen</c> (name, text = the categories expected, newest first, comma separated): presses the tell entry and asserts the options, their cap heights (still {name}_options) and that every option's text lies inside its plate.</item>
/// <item><c>informPick</c> (name): presses the first option and asserts the desk's lines and the traveller's answer came and the traveller still stands at the desk.</item>
/// <item><c>informShut</c> (name): clicks the traveller (DeskInspect.TravellerClicked, the traveller zone's click) and asserts no wheel opens: the intercom is the only way to talk.</item>
/// <item><c>informBack</c> (name): presses "&lt; Back" in the ring's centre, to the hub.</item>
/// <item><c>informPress</c> (name, text = the pill's label, exact): presses that pill of the ring with the virtual mouse and reports the pills and the bubble after it: a talk entry (Small talk) makes the traveller speak, a menu entry (Look &gt;) lists its sub-menu pills.</item>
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
        QaRunner.RegisterOp("informShut", Shut);
        QaRunner.RegisterOp("informPress", Press);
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

    private static IEnumerator Shut(QaRunner r, QaStep s)
    {
        string name = Name(s);
        DeskInspect inspect = QaGame.Find<DeskInspect>();
        TravellerWheel wheel = QaGame.Find<TravellerWheel>();
        inspect?.TravellerClicked();
        yield return Secs(0.8f);
        bool open = wheel != null && wheel.IsOpen;
        Rep(r, $"== {name}: the traveller was clicked; wheel {(open ? "OPEN" : "shut")}");
        r.Assert($"inform.{name}.noWheel", Owner, inspect != null && wheel != null && !open, open ? "a click on the traveller opened the wheel" : "a click on the traveller opened no wheel", "only the desk intercom opens the wheel");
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
        string[] want = (s.text ?? string.Empty).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(c => UiText.Category((ClueCategory)Enum.Parse(typeof(ClueCategory), c.Trim()))).ToArray();
        bool order = options.Count == want.Length;
        for (int i = 0; order && i < want.Length; i++)
            order = options[i].label.StartsWith(want[i] + ":", StringComparison.Ordinal) || (want[i] == UiText.Category(ClueCategory.Photo) && options[i].label == UiText.Get("confront.noValueLabel")); // a photo's look key is no text: its entry reads the plain label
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

    private static IEnumerator Press(QaRunner r, QaStep s)
    {
        string name = Name(s);
        TravellerWheel wheel = QaGame.Find<TravellerWheel>();
        List<(Button button, string label, float cap)> before = Pills(wheel);
        (Button button, string label, float cap) entry = before.FirstOrDefault(p => p.label == s.text);
        if (entry.button == null || !(QaGame.ScreenPoint(entry.button.gameObject) is Vector2 at))
        {
            r.Assert($"inform.{name}.pressed", Owner, false, $"no '{s.text}' pill on the ring to press (ring: {string.Join(" | ", before.Select(p => p.label))})", string.Empty);
            yield break;
        }
        int said = Said(wheel);
        yield return r.Input.Play(QaPaths.Click(at));
        yield return Secs(2.5f); // the desk's lines and the traveller's answer reach the bubble, or the sub-menu pills fly out
        var all = QaGame.Field(wheel, "_said") as List<DialogLine>;
        List<DialogLine> added = all != null ? all.Skip(said).ToList() : new List<DialogLine>();
        List<(Button button, string label, float cap)> after = Pills(wheel);
        bool menu = after.Count > 0 && !after.Select(p => p.label).SequenceEqual(before.Select(p => p.label)) && added.Count == 0;
        Rep(r, $"== {name}: pressed '{s.text}' at {Screen.width}x{Screen.height} by the virtual mouse; lines said: {string.Join(" / ", added.Select(l => (l.Speaker == DialogSpeaker.Desk ? "desk: " : "traveller: ") + l.Text))}; bubble now: '{(wheel.CurrentLine != null ? wheel.CurrentLine.Text : "none")}'; ring now: {string.Join(" | ", after.Select(p => $"'{p.label}' cap {p.cap:0.0} px"))}");
        r.Assert($"inform.{name}.worked", Owner, added.Count > 0 || menu, added.Count > 0 ? $"{added.Count} line(s) reached the bubble" : menu ? $"the ring shows its sub-menu: {string.Join(" | ", after.Select(p => p.label))}" : "the press changed nothing", "a talk pill makes the traveller speak, a menu pill opens its pills");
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
