#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore;
using Object = UnityEngine.Object;

/// <summary>
/// The rig ops of person_d1 (night 2026-11-11, the "person play" proof): day 1 played as the tutorial tells a new
/// player, by real input only. Every op presses and drags with the virtual mouse and keys, never calls a game
/// method in place of a click. Where a step cannot be done by real input, the op writes a FINDING line, says
/// "RIG HELP" and uses the smallest help; the findings go to person_report.txt (never to a red assertion, so a
/// game fault never hides the rest of the run).
/// <list type="bullet">
/// <item><c>personWatch</c>: starts listening for the verdict of each case (GameManager.Resolved) and clears the
/// readouts and the decision.</item>
/// <item><c>personQueue</c>: lists today's queue in person_report.txt (case number, traveller, liar, lie, fault), so a scenario names the case it plays.</item>
/// <item><c>personStep</c> (n = the tutorial step the plate must show, name = the still): writes the plate's header,
/// line and arrow, the size of each paper's click box on the screen, and takes the still.</item>
/// <item><c>personPick</c> (text = Destination or Valid Until, name): in inspect mode the pointer goes onto the
/// passport, waits for the lift, and presses the named value box on the lifted paper.</item>
/// <item><c>personRulebook</c> (name): takes the folder out of its pocket by a click on the painted book when it is
/// in, turns the reading view on, and presses the day's rule row (a drag of the folder clear of the passport when
/// the passport covers the rows).</item>
/// <item><c>personCalendar</c> (name): presses the calendar's date line (the office view when the reading view does
/// not show it).</item>
/// <item><c>personFace</c> (name): the office view, the traveller's hit zone pressed in inspect mode (their face is held;
/// <c>personPick</c> with the text Photo then pairs it with the passport's photo, the one pair that draws a readout).</item>
/// <item><c>personLook</c> (name): the pointer goes onto the passport in inspect mode and a still is taken lifted (the stamp's ink at a readable size).</item>
/// <item><c>personSettle</c>: waits until the camera is still (a stamp aimed on a moving camera lands off the pointer's spot).</item>
/// <item><c>personReadout</c> (text = a label, name): reads the compare readout at the bottom centre (its text decides; an empty strip
/// fails the step) and the line's look, keeps them for the decision and takes the still.</item>
/// <item><c>personDecide</c>: the decision of the case from the readouts' text kept (a MISMATCH or a DEVIATION LOGGED: deny;
/// else approve); <c>stampAim</c> with the text "readout" stamps it.</item>
/// <item><c>personVerdict</c> (name): asserts the case was scored correct and no citation slip came (text wrong: scored wrong, with a slip).</item>
/// <item><c>personDecide</c> with the text wrong: the opposite of the readouts, on purpose (person_wrong).</item>
/// <item><c>personDecide</c> with the text unproven: a denial with nothing read and nothing logged; <c>personVerdict</c> with the text unproven asserts it was scored an unproven denial with the slip's key citation.unproven (unproven_denial; n = 1 also asserts the case is a liar: unproven_liar).</item>
/// <item><c>personCitation</c> (name, n = the cap floor in px, default 11): reads the slip kept up by <c>stampHandBack</c> with the text keepSlip: shown, names the mistake, cap height, one penalty.</item>
/// <item><c>personToLiar</c> (n = most cases to skip, default 12): decides each traveller right by the DecideCorrectly cheat (rig help) until the one at the desk is a real liar; asserts one was reached.</item>
/// <item><c>personDeduction</c>: the unproven denial just scored costs money at once (a pay deduction above 0, no free warning) and sends nothing right (the ledger's wrong count is one up, its right count is not).</item>
/// <item><c>personPenalties</c> (n = the count): the day's citation count, the ledger's slips and its wrong verdicts all equal n.</item>
/// </list>
/// </summary>
public static class PersonPlayOps
{
    private const string Owner = "PERSON-PLAY";

    /// <summary>The decision the readouts give ("Approved" or "Denied"); null before personDecide. StampRig reads it for the text "readout".</summary>
    public static string Decision { get; private set; }

    private static readonly List<string> Readouts = new List<string>();
    private static bool _mismatch;
    private static CaseVerdict _verdict;

    /// <summary>Whether the case just decided is a liar (CaseInstance.IsLiar): unproven_denial asserts it plays a real liar.</summary>
    private static bool _liar;
    private static bool _accepted;
    private static float _stabilityBefore;
    private static CaseVerdict _lastVerdict;
    private static GameManager _watched;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("personWatch", Watch);
        QaRunner.RegisterOp("personQueue", QueueOp);
        QaRunner.RegisterOp("personStep", StepOp);
        QaRunner.RegisterOp("personPick", PickOp);
        QaRunner.RegisterOp("personRulebook", RulebookOp);
        QaRunner.RegisterOp("personCalendar", CalendarOp);
        QaRunner.RegisterOp("personReadout", ReadoutOp);
        QaRunner.RegisterOp("personFace", FaceOp);
        QaRunner.RegisterOp("personLook", LookOp);
        QaRunner.RegisterOp("personSettle", SettleOp);
        QaRunner.RegisterOp("personDecide", DecideOp);
        QaRunner.RegisterOp("personVerdict", VerdictOp);
        QaRunner.RegisterOp("personGrabBeside", GrabBeside);
        QaRunner.RegisterOp("personCitation", CitationOp);
        QaRunner.RegisterOp("personSlipDrag", SlipDragOp);
        QaRunner.RegisterOp("personPenalties", PenaltiesOp);
        QaRunner.RegisterOp("personToLiar", ToLiarOp);
        QaRunner.RegisterOp("personDeduction", DeductionOp);
        QaRunner.RegisterOp("personResultWatch", ResultWatchOp);
        QaRunner.RegisterOp("personScale", ScaleOp);
        QaRunner.RegisterOp("personHeld", HeldOp);
        QaRunner.RegisterOp("personRightClick", RightClickOp);
    }

    // ---------------- inspect-controls-rests: personResultWatch, personScale, personHeld, personRightClick ----------------

    private static float _watchShown = -1f, _watchGone = -1f;
    private static bool _watchOn, _watchBack;
    private static string _watchState = string.Empty;
    private static readonly Dictionary<string, float> Scales = new Dictionary<string, float>();

    /// <summary>The compare strip's opacity (0 when its bar is hidden or empty) and whether the desk's result line is drawn.</summary>
    private static void ResultNow(out float strip, out bool line, out string state)
    {
        CompareController compare = QaGame.Find<CompareController>();
        DeskInspect inspect = QaGame.Find<DeskInspect>();
        MatchBoard board = inspect != null ? QaGame.Field(inspect, "board") as MatchBoard : null;
        GameObject bar = compare != null ? QaGame.Field(compare, "officeBar") as GameObject : null;
        TMP_Text text = compare != null ? QaGame.Field(compare, "officeText") as TMP_Text : null;
        CanvasGroup group = bar != null ? bar.GetComponent<CanvasGroup>() : null;
        strip = bar != null && bar.activeInHierarchy && text != null && text.text.Length > 0 ? (group != null ? group.alpha : 1f) : 0f;
        line = board != null && board.Line.a != null;
        state = compare == null ? "no compare" : $"holding {compare.Holding}, paired {compare.Paired}, kept {QaGame.Field(compare, "_stripKept")}, kept age {UiMotion.Now - (float)QaGame.Field(compare, "_keptAt"):0.00} s, text '{(text != null ? text.text : string.Empty)}'";
    }

    /// <summary>
    /// <c>personResultWatch</c> (text = start): from now on, every frame, notes when a result (the strip or the desk's line) first shows and when
    /// both are gone, and whether either shows again after. text = check (name): asserts <c>result.fade.&lt;name&gt;</c>: the result went
    /// at most <c>f</c> seconds (default 1.65: ResultFade's hold and fade, 1.25 s, plus 0.4 s of slack for the editor's slow frames: 1.41 s was read on a loaded PC) after it showed, and stayed gone. The seconds are real time.
    /// </summary>
    private static IEnumerator ResultWatchOp(QaRunner r, QaStep s)
    {
        if (string.Equals(s.text, "start", StringComparison.OrdinalIgnoreCase))
        {
            _watchShown = _watchGone = -1f;
            _watchBack = false;
            _watchOn = true;
            r.StartCoroutine(Watching());
            yield break;
        }
        _watchOn = false;
        yield return null;
        float limit = s.f > 0f ? s.f : ResultFade.DefaultHold + ResultFade.DefaultFade + 0.4f;
        float took = _watchShown >= 0f && _watchGone >= 0f ? _watchGone - _watchShown : -1f;
        bool ok = took >= 0f && took <= limit && !_watchBack;
        string measured = $"result shown at {_watchShown:0.00}, gone at {_watchGone:0.00}, took {took:0.00} s (limit {limit:0.00}), showed again {_watchBack}, last state: {_watchState}";
        Rep(r, $"== result fade {Name(s)}: {measured}");
        r.Assert("result.fade." + Name(s), Owner, ok, measured, "the result's line and strip go within 1.25 s of the result and stay gone");
    }

    private static IEnumerator Watching()
    {
        while (_watchOn)
        {
            ResultNow(out float strip, out bool line, out string state);
            bool holding = QaGame.Find<CompareController>() is CompareController c && c.Holding; // a value held and waiting is not a result
            bool any = (strip > 0f && !holding) || line;
            if (any && _watchShown < 0f)
                _watchShown = Time.unscaledTime;
            else if (any && _watchGone >= 0f)
                _watchBack = true;
            else if (!any && _watchShown >= 0f && _watchGone < 0f)
                _watchGone = Time.unscaledTime;
            if (any)
                _watchState = $"strip {strip:0.00}, line {line}, {state}";
            yield return null;
        }
    }

    /// <summary>
    /// <c>personScale</c> (text = mark or check, name): mark notes the passport's world scale; check asserts <c>scale.&lt;name&gt;</c>: the scale
    /// now over the marked one is 1.00 within 1 percent (f percent when given). The proof that a paper keeps its size through a stamp.
    /// </summary>
    private static IEnumerator ScaleOp(QaRunner r, QaStep s)
    {
        yield return null;
        DeskDocument paper = Passport();
        if (paper == null)
        {
            r.Assert("scale." + Name(s), Owner, false, "no passport", string.Empty);
            yield break;
        }
        float now = paper.transform.lossyScale.x;
        if (string.Equals(s.text, "mark", StringComparison.OrdinalIgnoreCase))
        {
            Scales[Name(s)] = now;
            Rep(r, $"== scale mark {Name(s)}: {now:0.0000} (zone {paper.Zone})");
            yield break;
        }
        float then = Scales.TryGetValue(Name(s), out float t) ? t : 0f;
        float ratio = then > 0f ? now / then : 0f;
        float within = (s.f > 0f ? s.f : 1f) / 100f;
        string measured = $"scale {then:0.0000} then {now:0.0000}, ratio {ratio:0.000} (zone {paper.Zone})";
        Rep(r, $"== scale check {Name(s)}: {measured}");
        r.Assert("scale." + Name(s), Owner, Mathf.Abs(ratio - 1f) <= within, measured, "a paper keeps its size from the pick-up through the stamp");
    }

    /// <summary>personHeld (text = held or none, name): asserts <c>held.&lt;name&gt;</c>: a value is held on the workbench (CompareController.Holding) or none is; the inspect mode state is reported.</summary>
    private static IEnumerator HeldOp(QaRunner r, QaStep s)
    {
        yield return QaGame.Frames(3);
        CompareController compare = QaGame.Find<CompareController>();
        DeskInspect inspect = QaGame.Find<DeskInspect>();
        bool want = !string.Equals(s.text, "none", StringComparison.OrdinalIgnoreCase);
        bool held = compare != null && compare.Holding;
        string measured = $"value held {held} (expected {want}), inspect {(inspect != null && inspect.IsOn ? "on" : "off")}";
        Rep(r, $"== held {Name(s)}: {measured}");
        r.Assert("held." + Name(s), Owner, held == want, measured, "a right click lets go of a started compare pick, as it cancels other holds");
    }

    /// <summary>personRightClick: a right click where the pointer is.</summary>
    private static IEnumerator RightClickOp(QaRunner r, QaStep s)
    {
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(r.Input.Mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = r.Input.Position }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right));
        yield return null;
        yield return null;
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(r.Input.Mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = r.Input.Position });
        yield return QaGame.Frames(12);
    }

    // ---------------- helpers ----------------

    private static string Name(QaStep s) => QaRunner.Safe(string.IsNullOrEmpty(s.name) ? "step" : s.name);

    private static void Rep(QaRunner r, string line) => File.AppendAllText(Path.Combine(r.OutDir, "person_report.txt"), line + "\n");

    private static void Find(QaRunner r, string sev, string what, string evidence) => Rep(r, $"FINDING {sev}: {what} | {evidence}");

    private static string Px(Rect? rect) => rect is Rect x ? string.Format(CultureInfo.InvariantCulture, "{0:0}x{1:0} px at ({2:0},{3:0})", x.width, x.height, x.center.x, x.center.y) : "off screen";

    private static IEnumerator Secs(float seconds)
    {
        for (float end = Time.unscaledTime + seconds; Time.unscaledTime < end;)
            yield return null;
    }

    private static IEnumerator Still(QaRunner r, string name)
    {
        // a line types out at 40 characters a second (D26): a still taken mid-reveal shows a cut line ("Same time tomo", sweep 1129 fault 9)
        TravellerWheel wheel = Object.FindFirstObjectByType<TravellerWheel>();
        if (wheel != null)
            yield return QaGame.Until(() => wheel.LineShown, 5f, "the bubble's line typed out");
        r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"{QaRunner.Safe(name)}_{Screen.width}x{Screen.height}.png"));
        yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
    }

    private static bool Related(GameObject top, GameObject go) =>
        top != null && go != null && (top.transform.IsChildOf(go.transform) || go.transform.IsChildOf(top.transform));

    private static int _deskClicks;

    /// <summary>The desk view (true: a click on the desk) or the office view (false: TAB), as a player turns it; then the camera's blend.</summary>
    private static IEnumerator ToView(QaRunner r, bool reading)
    {
        DeskView view = QaGame.Find<DeskView>();
        if (view == null || view.IsOn == reading)
            yield break;
        if (reading)
        {
            // D81: a player enters the desk view by a click on the desk; the next click (the caller's press on the passport) lifts it
            yield return DocLookOps.DeskViewClickOp(r, new QaStep { op = "deskViewClick", text = "mat", name = "person" + ++_deskClicks });
            yield return QaGame.Until(() => view.IsOn, 3f, "the desk view");
            yield return Secs(1.2f);
            yield return QaGame.UntilCameraStill(8f);
            yield break;
        }
        // D81: TAB from the mat framing pans to the rack framing; a second TAB leaves
        for (int taps = 0; taps < 2 && view.IsOn != reading; taps++)
        {
            bool wasOn = view.IsOn, wasRack = view.RackFraming;
            yield return r.Input.Tap(Key.Tab);
            yield return QaGame.Until(() => view.IsOn != wasOn || view.RackFraming != wasRack, 3f, reading ? "the desk view" : "the office view");
            yield return Secs(0.8f);
        }
        yield return Secs(1.2f);
        yield return QaGame.UntilCameraStill(8f);
    }

    /// <summary>Presses <paramref name="go"/> at its screen point with the virtual mouse; false (and the press still made) when something else is under the pointer there.</summary>
    private static IEnumerator ClickOn(QaRunner r, GameObject go, string what, Action<bool> reached)
    {
        Vector2? p = QaGame.ScreenPoint(go);
        if (p == null)
        {
            Find(r, "S1", $"{what} is not on the screen", $"{go.name} has no screen point at {Screen.width}x{Screen.height}");
            reached(false);
            yield break;
        }
        GameObject top = QaGame.TopAt(p.Value);
        bool ok = Related(top, go);
        Rep(r, $"   press {what} at ({p.Value.x:0},{p.Value.y:0}): under the pointer {(top != null ? QaGame.Where(top) : "nothing")}{(ok ? string.Empty : " (NOT the target)")}; its box {Px(QaGame.ScreenRect(go))}");
        yield return r.Input.Play(QaPaths.Click(p.Value));
        reached(ok);
    }

    // ---------------- personWatch ----------------

    private static IEnumerator Watch(QaRunner r, QaStep s)
    {
        if (_watched != null)
            _watched.Resolved -= OnResolved;
        _watched = QaGame.Find<GameManager>();
        if (_watched != null)
            _watched.Resolved += OnResolved;
        _verdict = null;
        Decision = null;
        Readouts.Clear();
        _mismatch = false;
        Rep(r, $"== personWatch: {(_watched != null ? "listening" : "NO GameManager")} at {Screen.width}x{Screen.height}");
        yield return null;
    }

    private static void OnResolved(CaseInstance inst, CaseVerdict verdict, bool accepted, float stabilityBefore)
    {
        _verdict = verdict;
        _liar = inst != null && inst.IsLiar;
        _lastVerdict = verdict;
        _accepted = accepted;
        _stabilityBefore = stabilityBefore;
    }

    /// <summary>personQueue: one report line per case of today's queue (DayOrchestrator's cases), read by reflection.</summary>
    private static IEnumerator QueueOp(QaRunner r, QaStep s)
    {
        yield return null;
        var orchestrator = QaGame.Find<DayOrchestrator>();
        if (!(QaGame.Field(orchestrator, "_cases") is IReadOnlyList<CaseInstance> cases))
        {
            Rep(r, "== queue: no DayOrchestrator cases");
            yield break;
        }

        foreach (CaseInstance c in cases)
            Rep(r, $"== queue case {c.caseIndex} {c.visitorDisplayName}: kind {c.kind}, liar {c.IsLiar}, lie {c.lie}, directive {c.directiveFault}, forger {c.IsForger}, shouldAccept {c.ShouldAccept}");

        // text "has:Labourer;none:Displaced": a kind that must be in today's queue, and a kind that must not (kind order, gameplay-progression-57).
        foreach (string rule in (s.text ?? string.Empty).Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries))
        {
            bool wantIn = rule.StartsWith("has:");
            string kind = rule.Substring(rule.IndexOf(':') + 1);
            bool present = cases.Any(c => c.kind.ToString() == kind);
            if (present != wantIn)
                Find(r, "S2", $"the queue {(wantIn ? "lacks" : "holds")} kind {kind} (kind order)", $"rule '{rule}', {cases.Count} cases");
        }
    }

    // ---------------- personStep ----------------

    private static IEnumerator StepOp(QaRunner r, QaStep s)
    {
        yield return QaGame.Frames(10);
        string name = Name(s);
        GuidePrompt prompt = QaGame.Find<GuidePrompt>();
        string header = prompt != null ? prompt.Header : "(no prompt)";
        string line = prompt != null ? prompt.Line : string.Empty;
        bool shown = prompt != null && prompt.IsShown;
        object plate = prompt != null ? QaGame.Field(prompt, "plate") : null;
        Rect? plateRect = plate is Component c ? QaGame.ScreenRect(c.gameObject) : null;
        Rep(r, $"== step {name} ({Screen.width}x{Screen.height}): plate {(shown ? "shown" : "NOT shown")}, header '{header}', line '{line}', arrow {(prompt != null && prompt.ArrowShown ? "shown at " + prompt.ArrowAt : "hidden")}, plate {Px(plateRect)}");
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude).Where(p => p.isActiveAndEnabled && p.Sheet != null).OrderBy(p => p.Index))
            Rep(r, $"   paper {p.Index} {p.name} zone {p.Zone}: click box {Px(QaGame.ScreenRect(p.gameObject))}, sheet {Px(QaGame.ScreenRect(p.Sheet.gameObject))}, drawn paper {Px(QaGame.ScreenRect(p.PaperFace.gameObject))}{ArrowGap(prompt, p)}");
        bool expected = s.n <= 0 || (shown && header.Contains(s.n + "/"));
        if (!expected)
            Find(r, "S2", $"tutorial step {s.n} is not the one shown", $"header '{header}', line '{line}', still {name}");
        if (!string.IsNullOrEmpty(s.text) && !line.Contains(s.text))
            Find(r, "S3", $"the plate's line lacks '{s.text}'", $"line '{line}', still {name}");
        yield return Still(r, name);
    }

    /// <summary>The arrow's distance (px) to the middle of the paper as drawn, when the arrow shows ("" else).</summary>
    private static string ArrowGap(GuidePrompt prompt, DeskDocument p)
    {
        Rect? arrow = prompt != null && prompt.ArrowShown && QaGame.Field(prompt, "arrow") is Component a ? QaGame.ScreenRect(a.gameObject) : null;
        Rect? face = QaGame.ScreenRect(p.PaperFace.gameObject);
        return arrow == null || face == null ? string.Empty : string.Format(CultureInfo.InvariantCulture, ", arrow {0:0}x{1:0} px, {2:0} px from this paper's middle", arrow.Value.width, arrow.Value.height, Vector2.Distance(arrow.Value.center, face.Value.center));
    }

    // ---------------- personGrabBeside ----------------

    /// <summary>Presses 20 px (n) beside the passport on the counter as drawn (its own right edge at its middle row), drags it to the desk's middle and asserts it lay on the desk (a press beside the visible paper takes it).</summary>
    private static IEnumerator GrabBeside(QaRunner r, QaStep s)
    {
        DeskDocument p = Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude).Where(d => d.isActiveAndEnabled && d.Sheet != null && d.Zone == DeskZone.Counter).OrderBy(d => d.Index).FirstOrDefault();
        Rect? face = p != null ? QaGame.ScreenRect(p.PaperFace.gameObject) : null;
        string id = "person.grabBeside." + Name(s);
        if (face == null)
        {
            r.Assert(id, Owner, false, "no paper on the counter", string.Empty);
            yield break;
        }
        float gap = s.n > 0 ? s.n : 20f;
        // beside the face's own edge at its middle row, not past its screen box: a paper seen at a slant has a box
        // that reaches past its edge (D66: about 4 px at 1.8, so 20 px past the box was 24 px past the edge)
        Camera cam = QaGame.PointerCamera();
        Vector2 from = new Vector2(face.Value.xMax + gap, face.Value.center.y);
        if (cam != null)
        {
            // D82: the face is a solid (a shut passport's cover is its front half, not a unit quad): its edge from the paper
            Vector3 a = cam.WorldToScreenPoint(p.FaceEdge(false));
            Vector3 b = cam.WorldToScreenPoint(p.FaceEdge(true));
            Vector3 edge = b.x >= a.x ? b : a;
            from = new Vector2(edge.x + gap, edge.y);
        }
        GameObject top = QaGame.TopAt(from);
        bool hit = top != null && top.transform.IsChildOf(p.transform);
        Rep(r, $"== grabBeside at {Screen.width}x{Screen.height}: drawn paper {Px(face)}, click box {Px(QaGame.ScreenRect(p.gameObject))}, press {gap:0} px beside it at ({from.x:0},{from.y:0}) meets {(top != null ? QaGame.Where(top) : "nothing")}{(hit ? string.Empty : " (NOT the paper)")}");
        yield return Still(r, Name(s) + "_before");
        yield return r.Input.Play(QaPaths.Drag(QaPathKind.Plain, from, new Vector2(Screen.width * 0.5f, Screen.height * 0.16f), new Vector2(Screen.width, Screen.height)));
        yield return Secs(1.2f);
        bool onDesk = p.Zone == DeskZone.Desk;
        Rep(r, $"   after the drag the paper lies in zone {p.Zone}");
        r.Assert(id, Owner, hit && onDesk, $"the press {gap:0} px beside the paper {(hit ? "met" : "missed")} it and it lies in zone {p.Zone}", string.Empty);
    }

    /// <summary>The compare readout at the bottom centre as it shows (empty when its bar is hidden).</summary>
    private static string StripText(CompareController compare)
    {
        GameObject bar = compare != null ? QaGame.Field(compare, "officeBar") as GameObject : null;
        TMP_Text text = compare != null ? QaGame.Field(compare, "officeText") as TMP_Text : null;
        return bar != null && bar.activeInHierarchy && text != null ? text.text : string.Empty;
    }

    // ---------------- personPick ----------------

    private static ClueCategory CategoryOf(string text)
    {
        string t = (text ?? string.Empty).Replace(" ", string.Empty).ToLowerInvariant();
        if (t == "validuntil" || t == "expiry")
            return ClueCategory.Expiry;
        return Enum.TryParse(t, true, out ClueCategory c) ? c : ClueCategory.Destination;
    }

    private static DeskDocument Passport()
    {
        DeskStampTray tray = QaGame.Find<DeskStampTray>();
        return tray == null ? null : Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude).FirstOrDefault(p => p.isActiveAndEnabled && p.Sheet != null && p.Index == tray.Passport);
    }

    /// <summary>A screen point where <paramref name="paper"/> is what the pointer meets (a 5 by 5 grid over its sheet, its middle first), above the bottom band.</summary>
    private static bool TopPoint(DeskDocument paper, out Vector2 at)
    {
        Rect? rect = QaGame.ScreenRect(paper.Sheet.gameObject);
        at = default;
        if (rect == null)
            return false;
        Rect rr = rect.Value;
        for (int k = 0; k < 25; k++)
        {
            int i = (k + 12) % 25;
            Vector2 q = new Vector2(Mathf.Lerp(rr.xMin, rr.xMax, 0.1f + 0.2f * (i % 5)), Mathf.Lerp(rr.yMin, rr.yMax, 0.1f + 0.2f * (i / 5)));
            if (q.x < 0f || q.y < Screen.height * 0.12f || q.x > Screen.width || q.y > Screen.height)
                continue;
            GameObject hit = QaGame.TopAt(q);
            if (hit != null && hit.transform.IsChildOf(paper.transform))
            {
                at = q;
                return true;
            }
        }
        return false;
    }

    private static IEnumerator Away(QaRunner r)
    {
        yield return r.Input.MoveTo(new Vector2(Screen.width * 0.5f, Screen.height * 0.03f), 8);
        DeskDocument p = Passport();
        if (p != null)
            for (float end = Time.unscaledTime + 2f; Time.unscaledTime < end && (float)QaGame.Field(p, "_readNow") > 0f;)
                yield return null;
    }

    private static IEnumerator PickOp(QaRunner r, QaStep s)
    {
        string name = Name(s);
        string id = "person.pick." + name;
        DeskDocument paper = Passport();
        DeskInspect inspect = QaGame.Find<DeskInspect>();
        Camera cam = QaGame.PointerCamera();
        if (paper == null || paper.Zone != DeskZone.Desk || cam == null)
        {
            Find(r, "S1", "no passport on the desk to read", $"paper {(paper != null ? paper.Zone.ToString() : "none")}");
            r.Assert(id, Owner, false, "no passport on the desk", string.Empty);
            yield break;
        }
        yield return ToView(r, true);
        ClueCategory want = CategoryOf(s.text);
        int slot = -1;
        for (int i = 0; i < paper.SlotCount && slot < 0; i++)
            if (paper.FieldAt(i).Field.category == want)
                slot = i;
        if (slot < 0)
        {
            Find(r, "S1", $"the passport has no pickable box for {want}", $"{paper.SlotCount} boxes");
            r.Assert(id, Owner, false, $"no box for {want}", string.Empty);
            yield break;
        }
        DocumentField field = paper.FieldAt(slot).Field;
        Rep(r, $"== pick {name}: box {slot} '{field.label}' = '{field.value}' ({want}); inspect {(inspect != null && inspect.IsOn ? "on" : "OFF")}");
        yield return Away(r);
        if (!TopPoint(paper, out Vector2 on))
        {
            Find(r, "S1", "no point of the passport can be pressed", $"sheet {Px(QaGame.ScreenRect(paper.Sheet.gameObject))}");
            r.Assert(id, Owner, false, "no pressable point", string.Empty);
            yield break;
        }
        yield return r.Input.MoveTo(on, 8);
        float lift = 0f;
        for (float end = Time.unscaledTime + 3f; Time.unscaledTime < end;)
        {
            lift = (float)QaGame.Field(paper, "_readNow");
            if (lift >= 1f)
                break;
            yield return null;
        }
        yield return Secs(0.3f);
        Rep(r, $"   pointer at ({r.Input.Position.x:0},{r.Input.Position.y:0}) on the passport; lift clock {lift:0.00}; lifted sheet {Px(QaGame.ScreenRect(paper.Sheet.gameObject))}");
        if (lift < 1f)
            Find(r, "S1", "the passport does not lift under the pointer in inspect mode", $"clock {lift:0.00} after 3 s, inspect {(inspect != null && inspect.IsOn)}");
        yield return Still(r, name + "_lifted");

        Transform box = paper.Sheet.GetComponentsInChildren<Transform>(false).FirstOrDefault(t => t.name == $"Slot_{slot}");
        if (box == null)
        {
            Find(r, "S1", "the box has no quad", $"Slot_{slot}");
            r.Assert(id, Owner, false, "no box quad", string.Empty);
            yield break;
        }
        Vector3 sp = cam.WorldToScreenPoint(box.position);
        Vector2 at = new Vector2(sp.x, sp.y);
        Rect? boxRect = QaGame.ScreenRect(box.gameObject);
        GameObject top = QaGame.TopAt(at);
        Rep(r, $"   value box {Px(boxRect)}; under the pointer there {(top != null ? QaGame.Where(top) : "nothing")}");
        if (boxRect is Rect br && (br.width < 40f || br.height < 40f))
            Find(r, "S3", $"the {want} box on the lifted passport is {br.width:0}x{br.height:0} px", $"at {Screen.width}x{Screen.height}; still {name}_lifted");
        yield return r.Input.Play(QaPaths.Click(at));
        yield return QaGame.Frames(3);
        Peek(); // the result's strip leaves 1.25 s after it shows (ResultFade): read it first
        yield return Secs(0.5f);
        CompareController compare = QaGame.Find<CompareController>();
        bool held = (inspect != null && inspect.ValueHeld) || (compare != null && (compare.Holding || compare.Paired)) || StripText(compare).Length > 0 || _peek.Length > 0;
        Rep(r, $"   after the press: value held {held}; compare {(compare != null ? (compare.Holding ? "holding " + compare.SideA.Shown : compare.Paired ? "paired" : "empty") : "none")}");
        if (!held)
            Find(r, "S1", $"a press on the {want} box holds nothing", $"pointer ({at.x:0},{at.y:0}), under it {(top != null ? QaGame.Where(top) : "nothing")}; still {name}_picked");
        yield return Still(r, name + "_picked");
        r.Assert(id, Owner, held, held ? $"{want} held" : $"{want} not held", $"box {slot} {Px(boxRect)}");
    }

    // ---------------- personRulebook ----------------

    private static IEnumerator RulebookOp(QaRunner r, QaStep s)
    {
        string name = Name(s);
        string id = "person.rule." + name;
        DeskRulebook rb = QaGame.Find<DeskRulebook>();
        DeskView view = QaGame.Find<DeskView>();
        if (rb == null || !rb.gameObject.activeInHierarchy)
        {
            Find(r, "S1", "the rulebook is not on the desk on day 1", $"{(rb == null ? "no DeskRulebook" : "inactive")}; the tutorial step 4 names it");
            r.Assert(id, Owner, false, "no rulebook", string.Empty);
            yield break;
        }
        Rep(r, $"== rulebook {name}: pocket {rb.HasPocket}, in the pocket {rb.Pocketed}, shut {rb.Shut}, reading view {(view != null && view.IsOn)}");
        yield return Away(r);
        if (rb.Pocketed)
        {
            GameObject book = QaGame.GameObjectAt("Desk_RulebookFolded");
            bool onScreen = QaGame.ScreenPoint(book) != null;
            Rep(r, $"   the painted book (Desk_RulebookFolded): {(onScreen ? Px(QaGame.ScreenRect(book)) : "not on the screen in this view")}");
            if (!onScreen)
            {
                Find(r, "S2", "the red book that holds the rulebook is not on the screen in the reading view", "a player must turn to the office view first (TAB); no step says so");
                yield return ToView(r, false);
            }
            yield return Still(r, name + "_book");
            bool ok = false;
            yield return ClickOn(r, book, "the red book", v => ok = v);
            for (float end = Time.unscaledTime + 5f; Time.unscaledTime < end && (rb.Pocketed || rb.PocketMoving);)
                yield return null;
            yield return Secs(1f);
            Rep(r, $"   after the click: in the pocket {rb.Pocketed}, shut {rb.Shut}");
            if (rb.Pocketed)
                Find(r, "S1", "a click on the red book does not bring the rulebook out", $"reached {ok}");
        }
        yield return ToView(r, true);
        yield return Away(r);
        if (rb.Shut)
        {
            Rep(r, "   the folder is shut: a click on it opens it");
            GameObject card = (QaGame.Field(rb, "card") as Component)?.gameObject;
            bool ok = false;
            if (card != null)
                yield return ClickOn(r, card, "the shut folder", v => ok = v);
            yield return Secs(1.5f);
        }
        // a feature day opens the folder on its GUIDE page: a player turns to RULES by its tab
        Clickable[] tabs = (Clickable[])QaGame.Field(rb, "tabs");
        if (rb.Page != 0 && tabs.Length > 0 && tabs[0] != null)
        {
            Rep(r, $"   the folder shows page {rb.Page}: a click on the RULES tab turns to it");
            bool turned = false;
            yield return ClickOn(r, tabs[0].gameObject, "the RULES tab", v => turned = v);
            yield return Secs(1f);
            Rep(r, $"   after the click the folder shows page {rb.Page} (reached {turned})");
        }
        yield return Still(r, name + "_folder");

        // the day's rule row: the one that names the destination, else the first
        Clickable[] rows = (Clickable[])QaGame.Field(rb, "rows");
        var shownRows = rows.Where(c => c != null && c.gameObject.activeInHierarchy).ToList();
        foreach (Clickable c in shownRows)
            Rep(r, $"   row {Array.IndexOf(rows, c)}: '{c.GetComponentInChildren<TMP_Text>()?.text}' {Px(QaGame.ScreenRect(c.gameObject))}");
        if (shownRows.Count == 0)
        {
            Find(r, "S1", "the rulebook shows no rule row", $"page rules {(QaGame.Field(rb, "rulesPage") is GameObject g && g.activeInHierarchy)}, shut {rb.Shut}");
            r.Assert(id, Owner, false, "no rule row", string.Empty);
            yield break;
        }
        Clickable row = shownRows.FirstOrDefault(c => { string t = c.GetComponentInChildren<TMP_Text>()?.text ?? string.Empty; return t.IndexOf("destination", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("open", StringComparison.OrdinalIgnoreCase) >= 0; }) ?? shownRows[0];
        Vector2? rp = QaGame.ScreenPoint(row.gameObject);
        GameObject under = rp.HasValue ? QaGame.TopAt(rp.Value) : null;
        if (rp == null || !Related(under, row.gameObject))
        {
            Find(r, "S2", "the passport (or something else) covers the rulebook's rule row", $"row point {(rp.HasValue ? rp.Value.ToString() : "off screen")}, under it {(under != null ? QaGame.Where(under) : "nothing")}; still {name}_folder; the folder must be dragged clear first");
            yield return Clear(r, rb, under, rp);
            rp = QaGame.ScreenPoint(row.gameObject);
            under = rp.HasValue ? QaGame.TopAt(rp.Value) : null;
            yield return Still(r, name + "_folder_clear");
        }
        bool reached = false;
        Rep(r, $"   row chosen: {Array.IndexOf(rows, row)}");
        yield return ClickOn(r, row.gameObject, "the rule row", v => reached = v);
        yield return QaGame.Frames(3);
        Peek(); // the result's strip leaves 1.25 s after it shows (ResultFade): read it first
        yield return Still(r, name + "_row"); // taken in the hold: the strip and the line read
        r.Assert(id, Owner, reached, reached ? "the rule row pressed" : "the rule row was covered", $"row {Array.IndexOf(rows, row)}");
    }

    /// <summary>
    /// Clears the rule row by a real drag, as a player does. A paper over the row (<paramref name="under"/> at
    /// <paramref name="rowPoint"/>) is dragged right by its press there, off the folder: since D66 the open folder fills
    /// the mat's left part, so a drag of the folder to the left went into its pocket, and the mat keeps the open spread
    /// (rule 2), so the folder cannot clear a paper in the mat's middle. Anything else: the folder is dragged left.
    /// </summary>
    private static IEnumerator Clear(QaRunner r, DeskRulebook rb, GameObject under, Vector2? rowPoint)
    {
        var screen = new Vector2(Screen.width, Screen.height);
        if (under != null && rowPoint.HasValue && under.GetComponentInParent<DeskDocument>() != null)
        {
            Vector2 to = rowPoint.Value + new Vector2(Screen.width * 0.17f, 0f);
            Rep(r, $"   drag the paper over the row from ({rowPoint.Value.x:0},{rowPoint.Value.y:0}) to ({to.x:0},{to.y:0})");
            yield return r.Input.Play(QaPaths.Drag(QaPathKind.Plain, rowPoint.Value, to, screen));
            yield return Secs(1.5f);
            yield break;
        }
        Rect? fr = QaGame.ScreenRect(rb.gameObject);
        if (fr == null)
            yield break;
        Rect f = fr.Value;
        for (int k = 0; k < 144; k++)
        {
            Vector2 q = new Vector2(Mathf.Lerp(f.xMin, f.xMax, (k % 12 + 0.5f) / 12f), Mathf.Lerp(f.yMin, f.yMax, (k / 12 + 0.5f) / 12f));
            GameObject hit = QaGame.TopAt(q);
            if (hit == null || !hit.transform.IsChildOf(rb.transform))
                continue;
            Vector2 to = q + new Vector2(-Screen.width * 0.17f, 0f);
            Rep(r, $"   drag the folder from ({q.x:0},{q.y:0}) to ({to.x:0},{to.y:0})");
            yield return r.Input.Play(QaPaths.Drag(QaPathKind.Plain, q, to, screen));
            yield return Secs(1.5f);
            yield break;
        }
        Find(r, "S1", "no part of the rulebook folder can be pressed to move it", $"folder {Px(fr)}");
    }

    // ---------------- personCalendar ----------------

    private static IEnumerator CalendarOp(QaRunner r, QaStep s)
    {
        string name = Name(s);
        string id = "person.calendar." + name;
        DeskInspect inspect = QaGame.Find<DeskInspect>();
        DeskView view = QaGame.Find<DeskView>();
        Transform cal = inspect != null ? QaGame.Field(inspect, "calendar") as Transform : null;
        Rep(r, $"== calendar {name}: {(cal == null ? "no calendar" : cal.gameObject.activeInHierarchy ? "active" : "INACTIVE")}, reading view {(view != null && view.IsOn)}");
        if (cal == null || !cal.gameObject.activeInHierarchy)
        {
            Find(r, "S1", "the calendar's click box is not on the desk", "the tutorial step 5 names it");
            r.Assert(id, Owner, false, "no calendar", string.Empty);
            yield break;
        }
        yield return Away(r);
        bool turned = false;
        if (QaGame.ScreenPoint(cal.gameObject) == null)
        {
            Find(r, "S2", "the calendar is not on the screen in the reading view", "the player must turn to the office view (TAB) with a value held; no step says so");
            yield return ToView(r, false);
            turned = true;
        }
        yield return Still(r, name + "_before");
        bool reached = false;
        Rect? box = QaGame.ScreenRect(cal.gameObject);
        yield return ClickOn(r, cal.gameObject, "the calendar", v => reached = v);
        yield return QaGame.Frames(3);
        Peek(); // the result's strip leaves 1.25 s after it shows (ResultFade): read it first
        yield return Secs(0.5f);
        if (box is Rect b && (b.width < 40f || b.height < 40f))
            Find(r, "S3", $"the calendar's click box is {b.width:0}x{b.height:0} px", $"at {Screen.width}x{Screen.height}; still {name}_before");
        yield return Still(r, name + "_clicked");
        if (turned)
            yield return ToView(r, true);
        r.Assert(id, Owner, reached, reached ? "the calendar pressed" : "something else was under the pointer", $"box {Px(box)}");
    }

    // ---------------- personFace, personLook, personSettle ----------------

    private static IEnumerator FaceOp(QaRunner r, QaStep s)
    {
        string name = Name(s);
        string id = "person.face." + name;
        DeskInspect inspect = QaGame.Find<DeskInspect>();
        GuideDirector guide = QaGame.Find<GuideDirector>();
        Collider zone = guide != null ? QaGame.Field(guide, "traveller") as Collider : null;
        Rep(r, $"== face {name}: traveller zone {(zone == null ? "none" : zone.gameObject.activeInHierarchy ? "active" : "INACTIVE")}, inspect {(inspect != null && inspect.IsOn ? "on" : "OFF")}");
        if (zone == null || !zone.gameObject.activeInHierarchy)
        {
            Find(r, "S1", "the traveller cannot be pressed to hold their face", "no hit zone");
            r.Assert(id, Owner, false, "no traveller zone", string.Empty);
            yield break;
        }
        yield return Away(r);
        yield return ToView(r, false);
        Rect? box = QaGame.ScreenRect(zone.gameObject);
        bool reached = false;
        yield return ClickOn(r, zone.gameObject, "the traveller", v => reached = v);
        yield return Secs(0.5f);
        CompareController compare = QaGame.Find<CompareController>();
        bool held = compare != null && (compare.Holding || compare.Paired);
        Rep(r, $"   after the press: face held {held} ({(compare != null && compare.Holding ? compare.SideA.Shown : "-")}); strip '{StripText(compare)}'");
        if (!held)
            Find(r, "S1", "a press on the traveller in inspect mode holds no face", $"zone {Px(box)}, under the pointer reached {reached}; still {name}");
        yield return Still(r, name);
        r.Assert(id, Owner, held, held ? "face held" : "face not held", $"zone {Px(box)}");
    }

    private static IEnumerator LookOp(QaRunner r, QaStep s)
    {
        string name = Name(s);
        DeskDocument paper = Passport();
        if (paper == null || paper.Zone != DeskZone.Desk)
        {
            Rep(r, $"== look {name}: no passport on the desk");
            yield break;
        }
        yield return ToView(r, true);
        yield return Away(r);
        if (!TopPoint(paper, out Vector2 on))
        {
            Rep(r, $"== look {name}: no pressable point");
            yield break;
        }
        yield return r.Input.MoveTo(on, 8);
        for (float end = Time.unscaledTime + 3f; Time.unscaledTime < end && (float)QaGame.Field(paper, "_readNow") < 1f;)
            yield return null;
        yield return Secs(0.4f);
        Rep(r, $"== look {name}: pointer at ({r.Input.Position.x:0},{r.Input.Position.y:0}), lift clock {(float)QaGame.Field(paper, "_readNow"):0.00}, ink {(QaGame.Field(paper, "_stamps"))} print(s)");
        yield return Still(r, name);
        yield return Away(r);
    }

    private static IEnumerator SettleOp(QaRunner r, QaStep s)
    {
        yield return QaGame.UntilCameraStill(8f);
        yield return Secs(0.5f);
    }

    // ---------------- personReadout, personDecide ----------------

    /// <summary>The strip's line of the last result, read three frames after its press: the strip leaves half a second after a result (ResultFade), and the steps after a press (the view back, a still) take longer than that, so personReadout falls back on it when the strip has gone.</summary>
    private static string _peek = string.Empty;

    /// <summary>Keeps the strip's line when it shows a finished result (not a value held and waiting).</summary>
    private static void Peek()
    {
        CompareController compare = QaGame.Find<CompareController>();
        string line = StripText(compare);
        _peek = compare != null && !compare.Holding && line.Length > 0 ? line : string.Empty;
    }

    private static IEnumerator ReadoutOp(QaRunner r, QaStep s)
    {
        string name = Name(s);
        yield return Secs(0.4f);
        CompareController compare = QaGame.Find<CompareController>();
        DeskInspect inspect = QaGame.Find<DeskInspect>();
        MatchBoard board = inspect != null ? QaGame.Field(inspect, "board") as MatchBoard : null;
        GameObject bar = compare != null ? QaGame.Field(compare, "officeBar") as GameObject : null;
        TMP_Text text = compare != null ? QaGame.Field(compare, "officeText") as TMP_Text : null;
        string strip = bar != null && bar.activeInHierarchy && text != null ? text.text : string.Empty;
        if (strip.Length == 0)
            strip = _peek;
        _peek = string.Empty;
        FindingLook look = board != null ? board.Line.look : FindingLook.Info;
        string a = board != null ? board.Line.a : null, b = board != null ? board.Line.b : null;
        string last = board != null && board.Log.Count > 0 ? board.Log.Items[board.Log.Count - 1].Kind.ToString() : "none";
        Rep(r, $"== readout {name} ({s.text}): strip '{strip}' (bar {(bar != null && bar.activeInHierarchy ? "shown" : "hidden")}), line {a} to {b} look {look}, last finding {last}, findings {(board != null ? board.Log.Count : 0)}");
        // every other text on the screen that says MATCH
        foreach (TMP_Text t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude))
            if (t.gameObject.activeInHierarchy && t != text && t.text != null && t.text.IndexOf("MATCH", StringComparison.OrdinalIgnoreCase) >= 0)
                Rep(r, $"   other text with MATCH: {QaGame.Where(t.gameObject)} '{t.text}'");
        // the decision comes from the readout's text for every compare; an empty strip fails the step
        bool mismatch = strip.IndexOf("MISMATCH", StringComparison.OrdinalIgnoreCase) >= 0 || strip.IndexOf("EXPIRED", StringComparison.OrdinalIgnoreCase) >= 0 || strip.IndexOf("DEVIATION LOGGED", StringComparison.OrdinalIgnoreCase) >= 0; // a date held against today reads VALID or EXPIRED; a photo that differs reads DEVIATION LOGGED
        if (strip.Length == 0)
        {
            Find(r, "S2", $"the {s.text} compare gives no readout at the bottom centre", $"the strip is empty (line look {look}); still {name}");
            r.Assert("person.readout." + name, Owner, false, "the readout strip is empty", string.Empty);
        }
        Readouts.Add($"{s.text}: {(strip.Length > 0 ? strip : "(no readout, line " + look + ")")}");
        _mismatch |= mismatch;
        Rect? rect = text != null && strip.Length > 0 ? QaGame.ScreenRect(text.gameObject) : null;
        if (rect != null)
            Rep(r, $"   readout text box {Px(rect)}; cap height about {(text.fontSize > 0 ? text.fontSize * 0.7f : 0):0} px of font size {text.fontSize:0}");
        yield return Still(r, name);
    }

    private static IEnumerator DecideOp(QaRunner r, QaStep s)
    {
        Decision = _mismatch ? "Denied" : "Approved";
        // text wrong (person_wrong): the person reads the readouts and then makes the opposite call on purpose
        bool wrong = string.Equals(s.text, "wrong", StringComparison.OrdinalIgnoreCase);
        if (wrong)
            Decision = _mismatch ? "Approved" : "Denied";
        // text unproven (unproven_denial): a denial with nothing read and nothing logged
        bool unproven = string.Equals(s.text, "unproven", StringComparison.OrdinalIgnoreCase);
        if (unproven)
            Decision = "Denied";
        Rep(r, $"== decide{(wrong ? " (ON PURPOSE the opposite of the readouts)" : unproven ? " (UNPROVEN: nothing logged)" : string.Empty)}: {Decision} from the readouts: {string.Join("; ", Readouts)}");
        Readouts.Clear();
        _mismatch = false;
        yield return null;
    }

    // ---------------- personVerdict ----------------

    private static IEnumerator VerdictOp(QaRunner r, QaStep s)
    {
        string name = Name(s);
        yield return QaGame.Until(() => _verdict != null, 5f, "the case's verdict");
        // text wrong (person_wrong): the call was wrong on purpose, so the verdict must be wrong and carry a citation
        bool wrong = string.Equals(s.text, "wrong", StringComparison.OrdinalIgnoreCase);
        // text unproven (unproven_denial): a liar denied with no logged evidence is wrong, carries a slip, and names the evidence rule
        bool unproven = string.Equals(s.text, "unproven", StringComparison.OrdinalIgnoreCase);
        bool ok = _verdict != null && (unproven ? !_verdict.correct && _verdict.citationIssued && (_liar || s.n != 1) && _verdict.unprovenDenial && _verdict.MistakeKey == "citation.unproven"
            : wrong ? !_verdict.correct && _verdict.citationIssued : _verdict.correct && !_verdict.citationIssued);
        string measured = _verdict == null ? "no verdict" : $"case {_verdict.caseIndex1Based} {_verdict.visitorName}: {(_accepted ? "Approved" : "Denied")}, liar {_liar}, correct {_verdict.correct}, citation {_verdict.citationIssued}, pay {_verdict.payAwarded}, penalty {_verdict.moneyPenalty}, decision from the readouts {Decision}";
        Rep(r, $"== verdict {name}: {measured}");
        if (_verdict != null && _verdict.citationIssued && !wrong && !unproven)
            Find(r, "S1", "a citation slip came for a call that followed the tutorial and the readouts", measured);
        r.Assert("person.verdict." + name, Owner, ok, measured, string.Empty);
        _verdict = null;
        Decision = null;
        yield return Still(r, name + "_after");
    }

    // ---------------- personToLiar, personDeduction (unproven_denial_slip) ----------------

    private static IEnumerator ToLiarOp(QaRunner r, QaStep s)
    {
        GameManager game = QaGame.Find<GameManager>();
        int skipped = 0;
        for (int max = s.n > 0 ? s.n : 12; skipped < max; skipped++)
        {
            yield return QaGame.Until(QaGame.TravellerAtDesk, 90f, "a traveller at the desk");
            if (game.ActiveCase != null && game.ActiveCase.IsLiar)
                break;
            _verdict = null;
            DevCheats.Run(DevCheat.DecideCorrectly, RunManager.Instance, 0, 0f, null);
            yield return QaGame.Until(() => _verdict != null, 10f, "the cheat's verdict");
            yield return QaGame.Until(() => !QaGame.TravellerAtDesk(), 30f, "the traveller leaving");
        }

        bool liar = game.ActiveCase != null && game.ActiveCase.IsLiar;
        r.Assert("person.toLiar", Owner, liar, liar ? $"a real liar at the desk after {skipped} right calls: {game.ActiveCase.visitorDisplayName}" : $"no liar in {skipped} cases", string.Empty);
        _verdict = null;
        Decision = null;
        yield return null;
    }

    private static IEnumerator DeductionOp(QaRunner r, QaStep s)
    {
        ShiftLedger ledger = QaGame.Find<GameManager>().Ledger;
        CaseVerdict v = _lastVerdict;
        int right = ledger.CorrectCount, wrong = ledger.WrongCount;
        bool ok = v != null && v.unprovenDenial && v.moneyPenalty > 0 && !v.wasFreeWarning && wrong == 1 && right == ledger.verdicts.Count - 1;
        r.Assert("person.deduction." + Name(s), Owner, ok,
            $"unproven {v != null && v.unprovenDenial}, pay deduction {(v != null ? v.moneyPenalty : 0)} cr, free warning {v != null && v.wasFreeWarning}, ledger right {right} wrong {wrong} of {ledger.verdicts.Count}", "pay deduction above 0, no free warning, one more wrong call and no right one");
        yield return Still(r, Name(s));
    }

    // ---------------- personCitation, personPenalties ----------------

    /// <summary>The on-screen pixels of <paramref name="text"/>'s capitals on a desk paper: its font's cap line at its size (a world-space em is TmpFormText.WorldEmPerFontSize per size unit), up its own page, through <paramref name="camera"/>.</summary>
    private static float PaperCapPixels(TMP_Text text, Camera camera)
    {
        FaceInfo face = text.font.faceInfo;
        if (face.pointSize <= 0f)
            return 0f;
        float capLocal = face.capLine / face.pointSize * text.fontSize * TmpFormText.WorldEmPerFontSize;
        Transform t = text.transform;
        Vector3 a = camera.WorldToScreenPoint(t.position), b = camera.WorldToScreenPoint(t.TransformPoint(new Vector3(0f, capLocal, 0f)));
        return a.z <= 0f || b.z <= 0f ? 0f : Vector2.Distance(a, b);
    }

    /// <summary>The citation slip on the desk (DeskController.PrintSlip), or null.</summary>
    private static DeskDocument Slip() => QaGame.Field(QaGame.Find<DeskController>(), "_slip") as DeskDocument;

    /// <summary>Reports each printed line of <paramref name="slip"/> with its cap height on the screen and returns the least one; <paramref name="reason"/> is set when a line is the verdict's reason.</summary>
    private static float ReadSlip(QaRunner r, DeskDocument slip, Camera cam, string expected, ref string reason, string state)
    {
        float least = float.MaxValue;
        foreach (TMP_Text text in slip.Sheet.GetComponentsInChildren<TMP_Text>(false))
        {
            if (string.IsNullOrWhiteSpace(text.text) || !(text.GetComponent<Renderer>() is Renderer rend) || !rend.enabled || !slip.PrintShows(text) || text.font == null)
                continue;
            float cap = PaperCapPixels(text, cam);
            if (cap > 0f)
                least = Mathf.Min(least, cap);
            if (text.text.Trim() == expected)
                reason = text.text.Trim();
            Rep(r, $"   [{state}] {text.name}: '{text.text.Replace("\n", " / ")}' cap height {cap:0.0} px");
        }
        return least;
    }

    /// <summary>
    /// The citation slip of the verdict just made as the player meets it (D15: a desk paper, no button): it lies on the desk, it names the
    /// mistake (a printed line is the verdict's reason, of its key), its smallest printed line has a cap height of at least n px
    /// (default 10; text finding: a FINDING line only; text desk: the lift to read is measured too and must reach it), nothing holds the day (no pause source, the next traveller can be called), and one wrong call costs one penalty.
    /// </summary>
    private static IEnumerator CitationOp(QaRunner r, QaStep s)
    {
        string name = Name(s);
        string id = "person.citation." + name;
        float floor = s.n > 0 ? s.n : 10f;
        yield return QaGame.Until(() => Slip() != null && !Slip().IsSliding, 20f, "the citation slip on the desk");
        yield return Secs(1.5f);
        DeskDocument slip = Slip();
        Camera cam = Camera.main;
        bool shown = slip != null && slip.isActiveAndEnabled;
        string reason = string.Empty;
        string expected = _lastVerdict != null ? UiText.Format(_lastVerdict.MistakeKey, _lastVerdict.destinationLabel) : string.Empty;
        Rep(r, $"== citation {name} at {Screen.width}x{Screen.height}: slip {(shown ? "on the desk" : "NOT on the desk")}, zone {(shown ? slip.Zone.ToString() : "none")}, centre {(shown ? cam.WorldToScreenPoint(slip.transform.position).ToString("0") : "none")}");
        float least = ReadSlip(r, slip, cam, expected, ref reason, "at rest");
        float judged = least; // the cap height the floor judges: at rest, or (text desk) lifted, the way the player reads it
        if (string.Equals(s.text, "desk", StringComparison.OrdinalIgnoreCase))
        {
            // the lift to read (D82: in the desk view a click lifts the paper and the next click puts it back): click the slip until its lift clock is full, then measure again
            yield return r.Input.Play(QaPaths.Click(cam.WorldToScreenPoint(slip.transform.position)));
            for (float end = Time.unscaledTime + 3f; Time.unscaledTime < end && (float)QaGame.Field(slip, "_readNow") < 1f;)
                yield return null;
            yield return Secs(0.4f);
            float lifted = ReadSlip(r, slip, cam, expected, ref reason, "lifted");
            yield return Still(r, name + "_lifted");
            yield return r.Input.Play(QaPaths.Click(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f))); // the lifted slip is centred: a click puts it back
            judged = lifted;
            r.Assert(id + ".lift", Owner, lifted >= floor, $"least cap height lifted {lifted:0.0} px (floor {floor:0})", $"at {Screen.width}x{Screen.height}");
        }
        bool noHold = !PauseState.Shared.ClockHeld;
        Rep(r, $"   mistake key {(_lastVerdict != null ? _lastVerdict.MistakeKey : "none")}: expected '{expected}'; holds the day: {!noHold}");
        yield return Still(r, name);
        r.Assert(id + ".shown", Owner, shown, shown ? "the slip lies on the desk" : "no slip", string.Empty);
        r.Assert(id + ".names", Owner, reason.Length > 0, $"reason '{reason}'", $"key {(_lastVerdict != null ? _lastVerdict.MistakeKey : "none")}");
        r.Assert(id + ".noInput", Owner, noHold, "no pause source holds the day: 0 required inputs", string.Empty);
        if (!string.Equals(s.text, "finding", StringComparison.OrdinalIgnoreCase))
            r.Assert(id + ".cap", Owner, judged >= floor && judged < float.MaxValue, $"least cap height {judged:0.0} px (floor {floor:0})", $"at {Screen.width}x{Screen.height}");
        if (judged < floor)
            Find(r, "S2", $"the citation slip's smallest line has a cap height of {judged:0.0} px", $"floor {floor:0} px at {Screen.width}x{Screen.height}; still {name}");
        yield return PenaltiesOp(r, new QaStep { n = 1, name = name });
    }

    /// <summary>
    /// The slip is moved like a paper (a real drag, hold and let go: D67): picked at its centre, dragged n px to the right and down (default 90)
    /// and let go; it must rest within 8 px of where it was let go (its pick offset kept), with no move after the release.
    /// </summary>
    private static IEnumerator SlipDragOp(QaRunner r, QaStep s)
    {
        string name = Name(s);
        DeskDocument slip = Slip();
        Camera cam = Camera.main;
        if (slip == null)
            throw new InvalidOperationException("personSlipDrag: no slip on the desk.");
        Vector2 from = cam.WorldToScreenPoint(slip.transform.position);
        Vector2 to = from + new Vector2(s.n > 0 ? s.n : 90f, -(s.n > 0 ? s.n : 90f)); // down and to the right: open mat, clear of the folder
        QaPath path = QaPaths.Drag(QaPathKind.Plain, from, to, new Vector2(Screen.width, Screen.height));
        yield return r.Input.Play(path);
        yield return Secs(1.2f);
        Vector2 at = cam.WorldToScreenPoint(slip.transform.position);
        yield return Secs(1f);
        Vector2 later = cam.WorldToScreenPoint(slip.transform.position);
        float off = Vector2.Distance(at, to), moved = Vector2.Distance(at, later);
        Rep(r, $"== slip drag {name}: from {from:0} let go at {to:0}, rests at {at:0} ({off:0.0} px off), moved {moved:0.0} px after settling");
        r.Assert("person.slipDrag." + name + ".rest", Owner, off <= 8f, $"rests {off:0.0} px from where it was let go", "limit 8 px");
        r.Assert("person.slipDrag." + name + ".still", Owner, moved <= 8f, $"moved {moved:0.0} px after the release settled", "limit 8 px");
        yield return Still(r, name);
    }

    /// <summary>One wrong call counts one penalty: the day's citation count, the ledger's slips and its wrong verdicts all equal n, and (n 1) the stability moved once, by the verdict's delta.</summary>
    private static IEnumerator PenaltiesOp(QaRunner r, QaStep s)
    {
        int want = s.n;
        GameManager game = QaGame.Find<GameManager>();
        WorldState world = game != null ? game.World : null;
        ShiftLedger ledger = game != null ? game.Ledger : null;
        int today = world != null ? world.citationsToday : -1;
        int slips = ledger != null ? ledger.verdicts.Count(v => v.citationIssued) : -1;
        int wrongs = ledger != null ? ledger.verdicts.Count(v => !v.correct) : -1;
        float moved = world != null ? world.timelineStability - _stabilityBefore : 0f;
        bool once = want != 1 || _lastVerdict == null || Mathf.Abs(moved - _lastVerdict.stabilityDelta) < 0.011f;
        bool ok = today == want && slips == want && wrongs == want && once;
        string measured = $"citations today {today}, slips in the ledger {slips}, wrong verdicts {wrongs}, expected {want}; penalty {(_lastVerdict != null ? _lastVerdict.moneyPenalty : 0)} cr (free warning {_lastVerdict != null && _lastVerdict.wasFreeWarning}), stability moved {moved:0.00} vs the verdict's {(_lastVerdict != null ? _lastVerdict.stabilityDelta : 0f):0.00}";
        Rep(r, $"== penalties {Name(s)}: {measured}");
        r.Assert("person.penalties." + Name(s), Owner, ok, measured, string.Empty);
        yield return null;
    }
}
#endif
