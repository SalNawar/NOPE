#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

/// <summary>
/// DOC-LOOK's rig op (docs/pending/QA-RIG.md "Tracks' own ops"; FIX_PLAN
/// DOC-LOOK, BUG-9): <c>capHeight</c> measures the cap height on the screen
/// of every text printed on every desk paper shown now, through the camera the
/// pointer looks through, and asserts <c>capHeight.&lt;name&gt;</c>: each
/// paper's smallest data (a Value or a Hand, DeskDocument.Print names each
/// text by its role) at least CapHeight.DataFloorA1 pixels at a screen 1080
/// lines tall or more and CapHeight.DataFloorA2 under it, its smallest label
/// at least CapHeight.LabelFloorA2 at 720 lines and under. The measure is
/// the font's cap line at the text's size, from the text's place, projected
/// up its own page: what a reader sees, the reading view's tilt and the
/// paper's world size included. <c>coverHits</c> asserts
/// <c>coverHits.&lt;name&gt;</c> (DOC-LOOK review, S3): what a click, a hover
/// or a drag would meet (QaGame.TopAt, the event system's own raycast) at the
/// middle of each half of every booklet and of the rulebook folder shown now.
/// The step's text says the state it checks ("booklet=shut folder=open",
/// Expects): every booklet and the folder must be in it, a shut booklet's visa
/// page and a shut folder's left board, hidden, meet nothing of theirs, and
/// the half that shows meets them; open, both halves meet them. A step that
/// does not say both states, or finds no booklet or no folder to probe, fails
/// (the re-verify of ce69276, point 1: a missed open or shut, or a day with no
/// passport on the counter, is red, never a second look at the state before).
/// </summary>
public static partial class DocLookOps
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("capHeight", CapHeightOp);
        QaRunner.RegisterOp("coverHits", CoverHitsOp);
        QaRunner.RegisterOp("readRest", ReadRestOp);
        QaRunner.RegisterOp("readLift", ReadLiftOp);
        QaRunner.RegisterOp("readPick", ReadPickOp);
        QaRunner.RegisterOp("readSpread", ReadSpreadOp);
        RegisterDeskView();
        RegisterMachines();
    }

    /// <summary>
    /// doc-read-close's setup: drags every paper on the counter onto the mat,
    /// each to its own place of a 3 by 2 grid (screen shares 0.42, 0.55, 0.68
    /// across, 0.62 and 0.32 up), so the rest and the lift see them on the desk.
    /// </summary>
    private static IEnumerator ReadSpreadOp(QaRunner runner, QaStep step)
    {
        yield return null;
        Camera camera = QaGame.PointerCamera();
        int n = 0;
        foreach (DeskDocument paper in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
        {
            if (camera == null || paper.Sheet == null || paper.Zone != DeskZone.Counter || !TopPoint(paper, camera, out Vector2 from))
                continue;
            var to = new Vector2(Screen.width * (0.42f + 0.13f * (n % 3)), Screen.height * (n < 3 ? 0.62f : 0.32f));
            yield return runner.Input.Play(QaPaths.Drag(QaPathKind.Plain, from, to, new Vector2(Screen.width, Screen.height)));
            for (float end = Time.unscaledTime + 1f; Time.unscaledTime < end;)
                yield return null;
            n++;
        }
        runner.Assert("readSpread." + (string.IsNullOrEmpty(step.name) ? "papers" : step.name), "DOC-LOOK", n > 0, $"{n} papers moved to the desk", string.Empty);
    }

    /// <summary>
    /// doc-read-close (D65) compare across two lifted papers, in inspect mode:
    /// the pointer goes onto paper A, waits for the lift, clicks A's first box;
    /// leaves A through the bottom band (A settles), goes onto paper B, waits,
    /// clicks B's first box. Asserts
    /// <c>readPick.&lt;name&gt;</c>: A's box is still picked once A is back at
    /// rest, and the compare holds a pair. A still after each click.
    /// </summary>
    private static IEnumerator ReadPickOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "readPick." + (string.IsNullOrEmpty(step.name) ? "pair" : step.name);
        Camera camera = QaGame.PointerCamera();
        var papers = new List<(DeskDocument paper, Vector2 on)>();
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            if (camera != null && p.Sheet != null && p.Zone == DeskZone.Desk && SlotOf(p) != null && TopPoint(p, camera, out Vector2 on))
                papers.Add((p, on));
        if (papers.Count < 2)
        {
            runner.Assert(id, "DOC-LOOK", false, $"{papers.Count} papers with a box on the desk", "Two are needed.");
            yield break;
        }
        var notes = new List<string>();
        var chosen = new List<DeskDocument>(); // the two papers compared: a paper whose first box lies off the screen once lifted (an open passport lifts to the page under the click) is passed over
        CompareController compare = Object.FindAnyObjectByType<CompareController>(FindObjectsInactive.Exclude);
        bool paired = false, aPicked = false; // the pair is released a frame after the pick (its picks with it), so both are read at PairCompared
        float aNow = 1f;
        System.Action<CompareEvidence, CompareEvidence> onPair = (x, y) =>
        {
            paired = true;
            aNow = (float)QaGame.Field(chosen[0], "_readNow");
            foreach (object view in (IList)QaGame.Field(chosen[0], "_slots"))
                aPicked |= (bool)QaGame.Field(view, "Picked");
        };
        if (compare != null)
            compare.PairCompared += onPair;
        DeskDocument last = null; // the paper visited before (picked or passed over): it settles before the next one is entered
        foreach ((DeskDocument paper, Vector2 on) in papers)
        {
            if (chosen.Count == 2)
                break;
            // off the lifted paper first (it covers the others), through the bottom band where nothing lifts, until it settles
            yield return runner.Input.MoveTo(new Vector2(Screen.width * 0.5f, Screen.height * 0.03f), 1);
            if (last != null)
                yield return Settle(last);
            last = paper;
            yield return runner.Input.MoveTo(on, 1);
            for (float end = Time.unscaledTime + 0.4f; Time.unscaledTime < end;)
                yield return null;
            Vector3 slot = camera.WorldToScreenPoint(SlotOf(paper).position);
            GameObject top = QaGame.TopAt(slot);
            notes.Add($"{paper.name} lift {(float)QaGame.Field(paper, "_readNow"):0.00}, box at ({slot.x:0},{slot.y:0}) meets {(top != null ? top.name : "nothing")}");
            if (slot.x < 0f || slot.y < 0f || slot.x > Screen.width || slot.y > Screen.height)
            {
                notes.Add("box off the screen, passed over");
                continue;
            }
            chosen.Add(paper);
            yield return runner.Input.Play(QaPaths.Click(slot));
            for (float end = Time.unscaledTime + 0.4f; Time.unscaledTime < end;)
                yield return null;
            runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(id + "_click" + (chosen.Count - 1))}_{Screen.width}x{Screen.height}.png"));
            yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");
        }
        DeskDocument a = chosen.Count > 0 ? chosen[0] : papers[0].paper;
        if (compare != null)
            compare.PairCompared -= onPair;
        runner.Assert(id, "DOC-LOOK", aPicked && aNow <= 0f && paired,
                      $"A ({a.name}) lift {aNow:0.00}, picked {aPicked}; pair {paired}", string.Join("; ", notes));
    }

    /// <summary>The first pickable box of <paramref name="paper"/> (Slot_0), or null.</summary>
    private static Transform SlotOf(DeskDocument paper)
    {
        foreach (Transform t in paper.Sheet.GetComponentsInChildren<Transform>(false))
            if (t.name == "Slot_0")
                return t;
        return null;
    }

    /// <summary>
    /// doc-read-close (D65) at rest: each desk paper's world width against the
    /// table's at its common scale (DeskConfigSO.readClose, within 10 %),
    /// and the folder wider and taller on the screen than every paper. Asserts
    /// <c>readRest.&lt;name&gt;</c>; the detail lists each paper's world and
    /// screen size.
    /// </summary>
    private static IEnumerator ReadRestOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "readRest." + (string.IsNullOrEmpty(step.name) ? "papers" : step.name);
        Camera camera = QaGame.PointerCamera();
        DeskConfigSO config = null;
        var rows = new List<(DeskDocument paper, FormFrame frame, float w, float h, Rect screen)>();
        foreach (DeskDocument paper in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
        {
            if (paper.Sheet == null || paper.Zone != DeskZone.Desk || camera == null)
                continue;
            config ??= (DeskConfigSO)QaGame.Field(paper, "_config");
            rows.Add((paper, (FormFrame)QaGame.Field(paper, "_frame"), paper.Sheet.TransformVector(paper.Size.x, 0f, 0f).magnitude,
                      paper.Sheet.TransformVector(0f, paper.Size.y, 0f).magnitude, SheetRect(paper, camera)));
        }
        var wrong = new List<string>();
        var detail = new List<string>();
        if (config == null || rows.Count == 0)
            wrong.Add("no paper on the desk");
        else
            foreach (var r in rows)
            {
                float want = config.readClose.RestWidth(r.frame, r.paper.Size.x / r.paper.Size.y);
                detail.Add(string.Format(CultureInfo.InvariantCulture, "{0} {1}: {2:0}x{3:0} mm (table {4:0} mm wide), {5:0}x{6:0} px",
                                         r.paper.name, r.frame, r.w * 1000f, r.h * 1000f, want * 1000f, r.screen.width, r.screen.height));
                if (Mathf.Abs(r.w / want - 1f) > 0.1f)
                    wrong.Add($"{r.frame}: {r.w * 1000f:0} mm wide, the table {want * 1000f:0} mm");
            }
        DeskRulebook folder = Object.FindAnyObjectByType<DeskRulebook>(FindObjectsInactive.Exclude);
        Rect? fr = folder != null ? QaGame.ScreenRect(folder.gameObject) : null;
        if (fr != null)
        {
            // on the screen: the reading view looks straight down, so pixels there are proportional to millimetres
            detail.Add(string.Format(CultureInfo.InvariantCulture, "folder: {0:0}x{1:0} px", fr.Value.width, fr.Value.height));
            foreach (var r in rows)
                if (r.screen.width >= fr.Value.width || r.screen.height >= fr.Value.height)
                    wrong.Add($"{r.frame} ({r.screen.width:0}x{r.screen.height:0} px) is not smaller than the folder ({fr.Value.width:0}x{fr.Value.height:0} px)");
        }
        else
            wrong.Add("no folder shown");
        runner.Assert(id, "DOC-LOOK", wrong.Count == 0, $"{rows.Count} papers on the desk, {wrong.Count} wrong", string.Join("; ", detail) + (wrong.Count > 0 ? " | WRONG: " + string.Join("; ", wrong) : string.Empty));
    }

    /// <summary>
    /// doc-read-close (D65) in inspect mode: the pointer jumps onto each desk
    /// paper in turn (a point where that paper is on top) and clicks it (hover
    /// never lifts since 2026-12-02), stays <c>f</c> seconds (0.5 by default),
    /// clicks again to put it back, then jumps into the bottom band and stays as
    /// long. Asserts <c>readLift.&lt;name&gt;</c>: a lifted paper other than the
    /// open passport fills the frame (read-lift-size: the room above the band on
    /// the axis that limits first); its smallest value is marked in the detail
    /// when under 16 px cap height at 1080 lines and over (13 under); the open
    /// passport's page bars hold (D81), no edge off the screen, its bottom above readClose.bottomMargin,
    /// one paper lifted at a time, no frame of the lift or the settle moving
    /// more than 20 % of its travel, and the paper back at rest after the
    /// settle. The detail lists each paper's numbers.
    /// </summary>
    private static IEnumerator ReadLiftOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "readLift." + (string.IsNullOrEmpty(step.name) ? "papers" : step.name);
        Camera camera = QaGame.PointerCamera();
        float hold = step.f > 0f ? step.f : 0.5f;
        bool big = Screen.height >= 1080;
        float valueBar = big ? 16f : 13f, labelBar = big ? 9f : 0f, wrapBar = big ? 9f : 8f; // D79: a wrapped value (two lines) reads at 9 px cap at 1080 lines and over, 8 under
        var wrong = new List<string>();
        var detail = new List<string>();
        var papers = new List<DeskDocument>();
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            if (p.Sheet != null && p.Zone == DeskZone.Desk)
                papers.Add(p);
        Vector2 away = new Vector2(Screen.width * 0.5f, Screen.height * 0.03f);
        int lifted = 0;
        foreach (DeskDocument paper in papers)
        {
            yield return runner.Input.MoveTo(away, 1);
            yield return Settle(paper, camera);
            if (camera == null || !TopPoint(paper, camera, out Vector2 on))
            {
                detail.Add($"{paper.name}: no point where it is on top");
                continue;
            }
            Rect rest = SheetRect(paper, camera);
            yield return runner.Input.MoveTo(on, 1);
            // hover never lifts (the owner, 2026-12-02: "its hovering that makes it big"): a click lifts the paper to read
            var upTrace = new List<(float dt, Rect rect)>();
            bool tracing = true;
            runner.StartCoroutine(Trace(paper, camera, upTrace, () => tracing)); // from the click on, so no frame of the move goes unseen
            yield return runner.Input.Play(QaPaths.Click(on));
            var up = new List<Rect>();
            int most = 0;
            for (float end = Time.unscaledTime + hold; Time.unscaledTime < end;)
            {
                yield return null;
                up.Add(SheetRect(paper, camera));
                int now = 0;
                foreach (DeskDocument p in papers)
                    if (p != null && (float)QaGame.Field(p, "_readNow") > 0f)
                        now++;
                most = Mathf.Max(most, now);
            }
            float readNow = (float)QaGame.Field(paper, "_readNow");
            if (readNow < 1f)
            {
                detail.Add($"{paper.name}: not lifted (clock {readNow:0.00})");
                wrong.Add($"{paper.name} did not lift");
                continue;
            }
            lifted++;
            Rect top = up[up.Count - 1];
            (float value, float label, float wrapped) = LeastCaps(paper, camera, out string who);
            int overlaps = LiftTexts(runner, paper, camera, $"{id}_{papers.IndexOf(paper)}_{Screen.width}x{Screen.height}");
            float bottomPx = ((DeskConfigSO)QaGame.Field(paper, "_config")).readClose.bottomMargin * Screen.height;
            // D81 part D: an open passport lifts until the page under the click fills the height (the whole booklet passes the screen's edge): its bars are 20 px values and 12 px labels at 1080 lines (15 and 10 under)
            bool booklet = (FormFrame)QaGame.Field(paper, "_frame") == FormFrame.Booklet;
            // lift-fit (the owner, 2026-12-03: "too zoomed in"): the room is inside a margin of 6 % of the screen's height at the top and 2.5 % of its width at each side
            float fitMargin = 0.06f * Screen.height, fitSide = 0.025f * Screen.width;
            bool fills = !booklet && (top.width >= (Screen.width - 2f * fitSide) * 0.97f || top.height >= (Screen.height - fitMargin - bottomPx) * 0.97f);
            float valueBarNow = booklet ? (big ? 20f : 15f) : valueBar, labelBarNow = booklet ? (big ? 12f : 10f) : labelBar;
            tracing = false;
            float upStep = MostStep(rest, upTrace.ConvertAll(t => t.rect));
            int frames = up.FindIndex(r => Travel(r, top) <= 0.02f * Mathf.Max(1f, Travel(rest, top))) + 1;
            runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(id + "_" + papers.IndexOf(paper) + "_" + QaGame.Field(paper, "_frame"))}_{Screen.width}x{Screen.height}.png"));
            yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");
            // text "key": inspect mode ends with the paper lifted (SPACE), then starts again for the next paper
            if (step.text == "key")
                yield return runner.Input.Tap(UnityEngine.InputSystem.Key.Space);
            // the click-lift stays until the next click: a click where the pointer pressed puts it back (on the lifted paper, or a press elsewhere)
            var downTrace = new List<(float dt, Rect rect)>();
            tracing = true;
            runner.StartCoroutine(Trace(paper, camera, downTrace, () => tracing));
            yield return runner.Input.Play(QaPaths.Click(on));
            yield return runner.Input.MoveTo(away, 1);
            var down = new List<Rect>();
            for (float end = Time.unscaledTime + hold; Time.unscaledTime < end;)
            {
                yield return null;
                down.Add(SheetRect(paper, camera));
            }
            if (step.text == "key")
                yield return runner.Input.Tap(UnityEngine.InputSystem.Key.Space);
            tracing = false;
            float downStep = MostStep(top, downTrace.ConvertAll(t => t.rect)), back = Travel(down[down.Count - 1], rest);
            detail.Add($"{paper.name} down frames (ms:% of travel): {StepList(top, downTrace)}");
            detail.Add(string.Format(CultureInfo.InvariantCulture,
                "{0} {16}: rest {1:0}x{2:0} px, lifted {3:0}x{4:0} px at ({5:0},{6:0})-({7:0},{8:0}), value {9:0.0} px{17}, label {10:0.0} px{11}, lift {12} frames, most step {13:0}% up {14:0}% down, back {15:0.0} px, smallest: {18}, {19} text pairs overlap",
                paper.name, rest.width, rest.height, top.width, top.height, top.xMin, top.yMin, top.xMax, top.yMax, value, label, fills ? " (fills the frame)" : string.Empty,
                frames, upStep * 100f, downStep * 100f, back, QaGame.Field(paper, "_frame"), value + 1e-3f < valueBarNow ? $" (under the {valueBarNow} px bar)" : string.Empty, who, overlaps));
            // lift-fit 2 (the owner: "too zoomed in"): every kind fills at most its cap of the screen (72 %; the card 81 % of the height and 94.5 % of the width, the ticket 82 % and 73 %, for their value bars); it fills the room held to that cap
            FormFrame kind = (FormFrame)QaGame.Field(paper, "_frame");
            (float capH, float capW) = kind == FormFrame.Card ? (0.81f, 0.945f) : kind == FormFrame.Ticket ? (0.82f, 0.73f) : (0.72f, 0.72f);
            bool fillsCap = !booklet && (top.width >= Mathf.Min(Screen.width - 2f * fitSide, capW * Screen.width) * 0.97f || top.height >= Mathf.Min(Screen.height - fitMargin - bottomPx, capH * Screen.height) * 0.97f);
            if (!booklet && !fillsCap) // read-lift-size: every paper kind fills the room above the band, held to its cap
                wrong.Add($"{paper.name} does not fill the frame ({top.width:0}x{top.height:0} px)");
            if (!booklet && (top.height > capH * Screen.height + 1f || top.width > capW * Screen.width + 1f))
                wrong.Add($"{paper.name} passes its cap ({top.width:0}x{top.height:0} px = {top.height / Screen.height * 100f:0} % of the height, {top.width / Screen.width * 100f:0} % of the width)");
            if (!fills && value + 1e-3f < valueBarNow) // lift-whole-2: a paper that fills the frame at its whole-paper cap may stay under the bar
                wrong.Add($"{paper.name} value {value:0.0} px < {valueBarNow}");
            if (!fills && label + 1e-3f < labelBarNow)
                wrong.Add($"{paper.name} label {label:0.0} px < {labelBarNow}");
            if (wrapped > 0f)
            {
                detail.Add(string.Format(CultureInfo.InvariantCulture, "{0} wrapped value {1:0.0} px", paper.name, wrapped));
                if (!fills && wrapped + 1e-3f < wrapBar)
                    wrong.Add($"{paper.name} wrapped value {wrapped:0.0} px < {wrapBar}");
                WrappedValueLines(paper, wrong, detail);
            }
            if (top.xMin < 7f || top.xMax > Screen.width - 7f || (!booklet && top.yMax > Screen.height - 7f)) // lift-whole-2: whole, with a margin of 8 px (an open passport lets its other page pass the edge)
                wrong.Add($"{paper.name} leaves the screen (8 px margin)");
            if (!booklet && (top.xMin < fitSide - 1f || top.xMax > Screen.width - fitSide + 1f || top.yMax > Screen.height - fitMargin + 1f))
                wrong.Add($"{paper.name} lies inside the margin ({fitMargin:0} px top, {fitSide:0} px sides; left {top.xMin:0}, right {Screen.width - top.xMax:0}, top {Screen.height - top.yMax:0})");
            if (!booklet && top.yMin < bottomPx - 1f)
                wrong.Add($"{paper.name} bottom {top.yMin:0} px under the band {bottomPx:0} px");
            if (most > 1)
                wrong.Add($"{most} papers lifted at once");
            if (!MotionPreference.Reduced && (upStep > 0.2f || downStep > 0.2f))
                wrong.Add($"{paper.name} jumps {Mathf.Max(upStep, downStep) * 100f:0}% of the travel in one frame");
            if (back > 2f)
                wrong.Add($"{paper.name} is {back:0.0} px off its rest after the settle");
        }
        if (lifted == 0)
            wrong.Add("no paper lifted");
        runner.Assert(id, "DOC-LOOK", wrong.Count == 0,
                      string.Format(CultureInfo.InvariantCulture, "{0}x{1}{2}: {3} of {4} papers lifted, {5} wrong", Screen.width, Screen.height, MotionPreference.Reduced ? " reduced" : string.Empty, lifted, papers.Count, wrong.Count),
                      string.Join("; ", detail) + (wrong.Count > 0 ? " | WRONG: " + string.Join("; ", wrong) : string.Empty));
    }

    /// <summary>
    /// Waits until <paramref name="paper"/>'s lift clock is 0 (at most 2 s) and, given a <paramref name="camera"/>, until its sheet
    /// rect on that camera has held within 0.3 px for 1 s (at most 6 s): the reading view's framing focus springs the lens back
    /// (46.0 to 47.5 degrees) up to 1.4 s after the view's cut, with a still gap before it, so a rest read at once, or after a
    /// short still, is a rest on a moving lens (lift-settle-reading).
    /// </summary>
    private static IEnumerator Settle(DeskDocument paper, Camera camera = null)
    {
        for (float end = Time.unscaledTime + 2f; Time.unscaledTime < end && (float)QaGame.Field(paper, "_readNow") > 0f;)
            yield return null;
        yield return QaGame.Frames(2);
        if (camera == null)
            yield break;
        Rect last = SheetRect(paper, camera);
        float since = Time.unscaledTime;
        for (float end = Time.unscaledTime + 6f; Time.unscaledTime < end && Time.unscaledTime - since < 1f;)
        {
            yield return null;
            Rect now = SheetRect(paper, camera);
            if (Travel(now, last) > 0.3f)
                since = Time.unscaledTime;
            last = now;
        }
    }

    /// <summary>The screen rect (pixels, y up) of <paramref name="paper"/>'s sheet as drawn now: its four corners.</summary>
    private static Rect SheetRect(DeskDocument paper, Camera camera)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = camera.WorldToScreenPoint(paper.Sheet.TransformPoint(new Vector3((i % 2 - 0.5f) * paper.Size.x, (i / 2 - 0.5f) * paper.Size.y, 0f)));
            minX = Mathf.Min(minX, p.x);
            minY = Mathf.Min(minY, p.y);
            maxX = Mathf.Max(maxX, p.x);
            maxY = Mathf.Max(maxY, p.y);
        }
        return Rect.MinMaxRect(minX, minY, maxX, maxY);
    }

    /// <summary>How far apart two rects are (pixels): the larger of the centre's move and the size's change.</summary>
    private static float Travel(Rect a, Rect b) => Mathf.Max(Vector2.Distance(a.center, b.center), Mathf.Max(Mathf.Abs(a.width - b.width), Mathf.Abs(a.height - b.height)));

    /// <summary>Records the frame time and the sheet's rect of every frame while <paramref name="running"/> holds (the rect first moves at the click, before the op's own samples start).</summary>
    private static IEnumerator Trace(DeskDocument paper, Camera camera, List<(float dt, Rect rect)> into, System.Func<bool> running)
    {
        while (running())
        {
            yield return null;
            if (paper == null || camera == null)
                yield break;
            into.Add((Time.unscaledDeltaTime, SheetRect(paper, camera)));
        }
    }

    /// <summary>The frames that moved, each as "frame time in ms:share of the whole travel in %" (for the report: a step with a long frame time is the player's, one with a short frame time is the motion's).</summary>
    private static string StepList(Rect from, List<(float dt, Rect rect)> trace)
    {
        float whole = trace.Count > 0 ? Travel(from, trace[trace.Count - 1].rect) : 0f;
        var parts = new List<string>();
        Rect before = from;
        foreach ((float dt, Rect r) in trace)
        {
            float step = whole >= 1f ? Travel(before, r) / whole * 100f : 0f;
            if (step > 0.5f)
                parts.Add(string.Format(CultureInfo.InvariantCulture, "{0:0.0}:{1:0}", dt * 1000f, step));
            before = r;
        }
        return string.Join(" ", parts);
    }

    /// <summary>The largest one-frame move of <paramref name="frames"/> after <paramref name="from"/>, as a share of the whole travel (to the last rect); 0 for no travel.</summary>
    private static float MostStep(Rect from, List<Rect> frames)
    {
        float whole = frames.Count > 0 ? Travel(from, frames[frames.Count - 1]) : 0f;
        if (whole < 1f)
            return 0f;
        float most = 0f;
        Rect before = from;
        foreach (Rect r in frames)
        {
            most = Mathf.Max(most, Travel(before, r) / whole);
            before = r;
        }
        return most;
    }

    /// <summary>A screen point where <paramref name="paper"/> is what the pointer meets: its centre, else a point of a 5 by 5 grid inside it, above the bottom band.</summary>
    private static bool TopPoint(DeskDocument paper, Camera camera, out Vector2 at)
    {
        Rect r = SheetRect(paper, camera);
        for (int k = 0; k < 25; k++)
        {
            int i = (k + 12) % 25; // the centre first
            at = new Vector2(Mathf.Lerp(r.xMin, r.xMax, 0.1f + 0.2f * (i % 5)), Mathf.Lerp(r.yMin, r.yMax, 0.1f + 0.2f * (i / 5)));
            if (at.x < 0f || at.y < Screen.height * 0.1f || at.x > Screen.width || at.y > Screen.height)
                continue;
            GameObject hit = QaGame.TopAt(at);
            if (hit != null && hit.transform.IsChildOf(paper.transform))
                return true;
        }
        at = default;
        return false;
    }

    /// <summary>
    /// Writes lifttexts_&lt;name&gt;.tsv (one row a printed text of <paramref name="paper"/>: role, text, cap height in px, mesh bounds on the
    /// screen) and returns how many pairs of texts overlap (small-type-forms: a larger print must not run into its neighbour).
    /// </summary>
    private static int LiftTexts(QaRunner runner, DeskDocument paper, Camera camera, string name)
    {
        var rows = new List<string> { "role	text	capPx	x	y	w	h" };
        var rects = new List<Rect>();
        foreach (TMP_Text text in paper.Sheet.GetComponentsInChildren<TMP_Text>(false))
        {
            if (string.IsNullOrWhiteSpace(text.text) || !(text.GetComponent<Renderer>() is Renderer r) || !r.enabled || !paper.PrintShows(text) || text.font == null)
                continue;
            Bounds b = text.textBounds;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = camera.WorldToScreenPoint(text.transform.TransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, 0f)));
                x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y);
            }
            var box = Rect.MinMaxRect(x0, y0, x1, y1);
            rects.Add(box);
            rows.Add(string.Join("	", text.name, text.text.Replace((char)10, (char)32), CapPixels(text, camera).ToString("0.0", CultureInfo.InvariantCulture),
                                 box.x.ToString("0"), box.y.ToString("0"), box.width.ToString("0"), box.height.ToString("0")));
        }
        System.IO.File.WriteAllLines(System.IO.Path.Combine(runner.OutDir, $"lifttexts_{QaRunner.Safe(name)}.tsv"), rows);
        int pairs = 0;
        for (int i = 0; i < rects.Count; i++)
            for (int j = i + 1; j < rects.Count; j++)
                if (rects[i].Overlaps(rects[j]))
                    pairs++;
        return pairs;
    }

    /// <summary>The smallest value's (Value or Hand) and the smallest label's cap height on the screen on <paramref name="paper"/> (pixels; 0: none).</summary>
    private static (float value, float label, float wrapped) LeastCaps(DeskDocument paper, Camera camera) => LeastCaps(paper, camera, out _);

    /// <summary>LeastCaps, and <paramref name="who"/>: the text of the smallest value and of the smallest label (small-type-forms: a number alone does not say which print to enlarge).</summary>
    private static (float value, float label, float wrapped) LeastCaps(DeskDocument paper, Camera camera, out string who)
    {
        float value = float.MaxValue, label = float.MaxValue, wrapped = float.MaxValue;
        string valueText = string.Empty, labelText = string.Empty;
        foreach (TMP_Text text in paper.Sheet.GetComponentsInChildren<TMP_Text>(false))
        {
            if (string.IsNullOrWhiteSpace(text.text) || !(text.GetComponent<Renderer>() is Renderer r) || !r.enabled || !paper.PrintShows(text) || text.font == null)
                continue;
            float px = CapPixels(text, camera);
            if (px <= 0f)
                continue;
            if (text.name == nameof(FormTextRole.Value) && text.lineSpacing < 0f) // TmpFormText.OnArt sets WrapLineSpacing on a value wrapped to two lines (D79)
                wrapped = Mathf.Min(wrapped, px);
            else if ((text.name == nameof(FormTextRole.Value) || text.name == nameof(FormTextRole.Hand)) && px < value)
                (value, valueText) = (px, text.text);
            else if (text.name == nameof(FormTextRole.Label) && px < label)
                (label, labelText) = (px, text.text);
        }
        who = $"value '{valueText.Replace((char)10, (char)32)}', label '{labelText.Replace((char)10, (char)32)}'";
        return (value == float.MaxValue ? 0f : value, label == float.MaxValue ? 0f : label, wrapped == float.MaxValue ? 0f : wrapped);
    }

    /// <summary>
    /// D79 for a value wrapped to two lines on <paramref name="paper"/>: it prints at most two lines (the textInfo's count; one when it fits one line in its wrap box).
    /// The pixel box (clear of the label above and the row below) is measured on the readLift still, not here: the mesh
    /// bounds of a text read mid-lift gave the paper's rest size, four times too small.
    /// </summary>
    private static void WrappedValueLines(DeskDocument paper, List<string> wrong, List<string> detail)
    {
        foreach (TMP_Text value in paper.Sheet.GetComponentsInChildren<TMP_Text>(false))
        {
            if (value.name != nameof(FormTextRole.Value) || value.lineSpacing >= 0f || string.IsNullOrWhiteSpace(value.text))
                continue;
            detail.Add($"wrapped '{value.text.Replace('\n', ' ')}': {value.textInfo.lineCount} lines");
            if (value.textInfo.lineCount > 2) // the wrap box holds two lines; a value that fits one line there (a larger share than its own place gave) stays on one
                wrong.Add($"wrapped value '{value.text}' prints {value.textInfo.lineCount} lines, over 2");
        }
    }

    private static IEnumerator CoverHitsOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "coverHits." + (string.IsNullOrEmpty(step.name) ? "covers" : step.name);
        bool? bookletShut = Expects(step.text, "booklet"), folderShut = Expects(step.text, "folder");
        if (bookletShut == null || folderShut == null)
        {
            runner.Assert(id, "DOC-LOOK", false, "no expected state",
                          $"The step's text must say the state it checks of both, as \"booklet=shut folder=open\" (it says '{step.text}').");
            yield break;
        }
        Camera camera = QaGame.PointerCamera();
        if (camera == null)
        {
            runner.Assert(id, "DOC-LOOK", false, "no camera", "No pointer camera to probe through.");
            yield break;
        }
        var wrong = new List<string>();
        int probes = 0, booklets = 0;
        foreach (DeskDocument paper in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
        {
            PaperCover cover = paper.Sheet != null ? paper.Sheet.GetComponentInChildren<PaperCover>(false) : null;
            if (cover == null)
                continue; // no booklet
            booklets++;
            bool shut = (bool)QaGame.Field(cover, "_shut");
            if (shut != bookletShut.Value)
                wrong.Add($"{paper.name} is {State(shut)}, the step checks it {State(bookletShut.Value)}");
            // a counter paper's grab pad reaches 24 px past the sheet (GrabPad, a press anywhere near takes the paper): on a small
            // shut passport it covers the hidden visa half. Fit it to the sheet alone, so the probe judges the page's own boxes.
            paper.FitGrabPad(camera, 0f, 0f, null);
            float spine = (float)QaGame.Field(cover, "_spine");
            float bottom = -paper.Size.y / 2f, top = paper.Size.y / 2f;
            Probe(paper.name + " visa page", paper.Sheet.TransformPoint(new Vector3(0f, (spine + top) / 2f, 0f)), paper.transform, !bookletShut.Value, camera, wrong, ref probes);
            Probe(paper.name + " data page", paper.Sheet.TransformPoint(new Vector3(0f, (bottom + spine) / 2f, 0f)), paper.transform, true, camera, wrong, ref probes);
        }
        if (booklets == 0)
            wrong.Add("no booklet is shown, so no passport's halves were probed");
        DeskRulebook folder = Object.FindAnyObjectByType<DeskRulebook>(FindObjectsInactive.Exclude);
        FolderCover board = folder != null ? folder.GetComponentInChildren<FolderCover>(true) : null;
        if (board != null && QaGame.Field(folder, "folderFace") is Renderer face && face != null)
        {
            if (folder.Shut != folderShut.Value)
                wrong.Add($"the folder is {State(folder.Shut)}, the step checks it {State(folderShut.Value)}");
            float left = DeskRulebook.BodyCentreX - DeskRulebook.BodyWidth / 2f, right = DeskRulebook.BodyCentreX + DeskRulebook.BodyWidth / 2f;
            Probe("folder left board", face.transform.TransformPoint(new Vector3((left + board.Spine) / 2f, DeskRulebook.BodyCentreY, 0f)), folder.transform, !folderShut.Value, camera, wrong, ref probes);
            Probe("folder right sheet", face.transform.TransformPoint(new Vector3((board.Spine + right) / 2f, DeskRulebook.BodyCentreY, 0f)), folder.transform, true, camera, wrong, ref probes);
        }
        else
            wrong.Add("no rulebook folder with its cover is shown, so its halves were not probed");
        runner.Assert(id, "DOC-LOOK", wrong.Count == 0,
                      $"booklet {State(bookletShut.Value)}, folder {State(folderShut.Value)}: {booklets} booklet(s), {probes} probes, {wrong.Count} wrong", string.Join("; ", wrong));
    }

    /// <summary>
    /// What a coverHits step's <paramref name="text"/> says it checks of
    /// <paramref name="what"/> ("booklet" or "folder"): pairs such as
    /// "booklet=shut folder=open", in any order and case, a space, a comma or a
    /// semicolon between. True for shut, false for open, null when the text
    /// does not say (or says neither word), which fails the step.
    /// </summary>
    public static bool? Expects(string text, string what)
    {
        foreach (string pair in (text ?? string.Empty).Split(new[] { ' ', ',', ';' }, System.StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = pair.IndexOf('=');
            if (eq <= 0 || !string.Equals(pair.Substring(0, eq), what, System.StringComparison.OrdinalIgnoreCase))
                continue;
            string state = pair.Substring(eq + 1);
            if (string.Equals(state, "shut", System.StringComparison.OrdinalIgnoreCase))
                return true;
            return string.Equals(state, "open", System.StringComparison.OrdinalIgnoreCase) ? false : (bool?)null;
        }
        return null;
    }

    /// <summary>"shut" or "open".</summary>
    private static string State(bool shut) => shut ? "shut" : "open";

    /// <summary>
    /// What the pointer meets at <paramref name="world"/> (through
    /// <paramref name="camera"/>) against what it should: a part of
    /// <paramref name="owner"/> when <paramref name="takes"/>, anything else
    /// (or nothing) when not; a wrong meeting goes into <paramref name="wrong"/>.
    /// </summary>
    private static void Probe(string what, Vector3 world, Transform owner, bool takes, Camera camera, List<string> wrong, ref int probes)
    {
        Vector3 screen = camera.WorldToScreenPoint(world);
        if (screen.z <= 0f || screen.x < 0f || screen.y < 0f || screen.x > Screen.width || screen.y > Screen.height)
        {
            wrong.Add($"{what}: off the screen");
            return;
        }
        probes++;
        GameObject top = QaGame.TopAt(screen);
        bool met = top != null && top.transform.IsChildOf(owner);
        if (met != takes)
            wrong.Add(takes ? $"{what} shows but the pointer meets {(top != null ? QaGame.Where(top) : "nothing")}" : $"{what} is hidden but the pointer meets {QaGame.Where(top)}");
    }

    private static IEnumerator CapHeightOp(QaRunner runner, QaStep step)
    {
        yield return null;
        Camera camera = QaGame.PointerCamera();
        string name = string.IsNullOrEmpty(step.name) ? "papers" : step.name;
        if (camera == null)
        {
            runner.Assert("capHeight." + name, "DOC-LOOK", false, "no camera", "No pointer camera to measure through.");
            yield break;
        }
        bool a1 = Screen.height >= 1000;
        float dataFloor = a1 ? CapHeight.DataFloorA1 : CapHeight.DataFloorA2;
        float labelFloor = a1 ? 0f : CapHeight.LabelFloorA2;
        float leastData = float.MaxValue, leastLabel = float.MaxValue;
        string leastDataAt = string.Empty, leastLabelAt = string.Empty;
        int papers = 0, texts = 0;
        foreach (DeskDocument paper in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
        {
            if (paper.Sheet == null)
                continue;
            papers++;
            foreach (TMP_Text text in paper.Sheet.GetComponentsInChildren<TMP_Text>(false))
            {
                if (string.IsNullOrWhiteSpace(text.text) || !(text.GetComponent<Renderer>() is Renderer r) || !r.enabled || !paper.PrintShows(text) || text.font == null)
                    continue;
                bool data = text.name == nameof(FormTextRole.Value) || text.name == nameof(FormTextRole.Hand);
                bool label = text.name == nameof(FormTextRole.Label);
                if (!data && !label)
                    continue;
                float px = CapPixels(text, camera);
                if (px <= 0f)
                    continue;
                texts++;
                string at = $"{paper.name}:{text.text.Replace('\n', ' ')}";
                if (data && px < leastData)
                {
                    leastData = px;
                    leastDataAt = at;
                }
                if (label && px < leastLabel)
                {
                    leastLabel = px;
                    leastLabelAt = at;
                }
            }
        }
        bool dataOk = papers > 0 && leastData != float.MaxValue && leastData + 1e-3f >= dataFloor;
        bool labelOk = leastLabel == float.MaxValue || leastLabel + 1e-3f >= labelFloor;
        string measured = string.Format(CultureInfo.InvariantCulture, "{0}x{1}: data {2:0.0} px (floor {3:0}), label {4:0.0} px (floor {5:0}), {6} texts on {7} papers",
                                        Screen.width, Screen.height, leastData == float.MaxValue ? 0f : leastData, dataFloor,
                                        leastLabel == float.MaxValue ? 0f : leastLabel, labelFloor, texts, papers);
        runner.Assert("capHeight." + name, "DOC-LOOK", dataOk && labelOk, measured, $"smallest data '{leastDataAt}', smallest label '{leastLabelAt}'");
    }

    /// <summary>The on-screen pixels of <paramref name="text"/>'s capitals: its font's cap line at its size (a world-space em is TmpFormText.WorldEmPerFontSize per size unit), up its own page, through <paramref name="camera"/>.</summary>
    private static float CapPixels(TMP_Text text, Camera camera)
    {
        FaceInfo face = text.font.faceInfo;
        if (face.pointSize <= 0f)
            return 0f;
        float capLocal = face.capLine / face.pointSize * text.fontSize * TmpFormText.WorldEmPerFontSize;
        Transform t = text.transform;
        Vector3 baseline = t.position;
        Vector3 cap = t.TransformPoint(new Vector3(0f, capLocal, 0f));
        Vector3 a = camera.WorldToScreenPoint(baseline), b = camera.WorldToScreenPoint(cap);
        if (a.z <= 0f || b.z <= 0f)
            return 0f;
        return Vector2.Distance(a, b);
    }
}
#endif
