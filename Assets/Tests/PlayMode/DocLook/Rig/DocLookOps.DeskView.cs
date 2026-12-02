#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// desk-top-view's rig ops (D81, D82; Saleh 2026-11-28: "when I click on the desk its 90 degrees on top", "I should be able to move
/// documents on the desk but not open them and highlight them until I go desk view"):
/// <list type="bullet">
/// <item><c>deskViewAssert</c> (n 1 the desk view, n 0 the office view): the view is as asked, the camera looks within 1 degree of
/// straight down and it is the one wide framing (Saleh 2026-12-01, "this view should be the defult view when in top view"): the mat whole
/// on the screen and both daters whole on it. Each desk paper's width at rest against the old reading view (OldRestWidth) is in the
/// detail only (a lifted paper is read at its own size: ReadClose). Asserts <c>deskView.&lt;name&gt;</c>.</item>
/// <item><c>deskViewClick</c> (text "mat" or "paper"): a plain click in the office view takes the view down, and lifts nothing.
/// Asserts <c>deskViewClick.&lt;name&gt;</c>.</item>
/// <item><c>deskViewOffice</c>: in the office view the pointer rests on every desk paper and nothing lifts or tints; SPACE then takes
/// the view down with inspect mode on. Asserts <c>deskViewOffice.&lt;name&gt;</c>.</item>
/// <item><c>deskViewLift</c>: in the desk view a plain click lifts a paper, a second click and a click elsewhere put it back within
/// 8 px of its rest, and one paper is lifted at a time. Asserts <c>deskViewLift.&lt;name&gt;</c>.</item>
/// <item><c>deskViewRack</c>: the stamps' view (TAB) is the desk view's one framing: straight down within 1 degree, and both daters whole on the
/// screen. Asserts <c>deskViewRack.&lt;name&gt;</c>.</item>
/// </list>
/// </summary>
public static partial class DocLookOps
{
    private static void RegisterDeskView()
    {
        QaRunner.RegisterOp("deskViewAssert", DeskViewAssertOp);
        QaRunner.RegisterOp("deskViewClick", DeskViewClickOp);
        QaRunner.RegisterOp("deskViewOffice", DeskViewOfficeOp);
        QaRunner.RegisterOp("deskViewLift", DeskViewLiftOp);
        QaRunner.RegisterOp("liftPageAlone", LiftPageAloneOp);
        QaRunner.RegisterOp("deskViewRack", DeskViewRackOp);
        QaRunner.RegisterOp("deskViewObjects", DeskViewObjectsOp);
        QaRunner.RegisterOp("deskViewStill", DeskViewStillOp);
        QaRunner.RegisterOp("scannerLidFrame", ScannerLidFrameOp);
        QaRunner.RegisterOp("scannerTopLook", ScannerTopLookOp);
    }

    /// <summary>
    /// A desk paper's width at rest in the old reading view (pixels): the doc_read_close run of 2026-11-28 08:21 (a1_reading and a4_reading,
    /// readRest), by kind, at a screen 1080 lines tall and under. The open passport's is the permit's scaled by their table widths
    /// (207 of 245 mm), as the run had no passport on its desk.
    /// </summary>
    private static float OldRestWidth(FormFrame frame, bool big)
    {
        switch (frame)
        {
            case FormFrame.Card: return big ? 105f : 73f;
            case FormFrame.Ticket: return big ? 241f : 165f;
            case FormFrame.Booklet: return big ? 154f : 105f;
            default: return big ? 182f : 125f;
        }
    }

    private static List<DeskDocument> DeskPapers()
    {
        var papers = new List<DeskDocument>();
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            if (p.Sheet != null && p.Zone == DeskZone.Desk)
                papers.Add(p);
        return papers;
    }

    /// <summary>The sheet's width on the screen (pixels): the distance between its two side edges' middles, whatever its turn.</summary>
    private static float SheetWidthPx(DeskDocument paper, Camera camera)
    {
        Vector3 a = camera.WorldToScreenPoint(paper.Sheet.TransformPoint(new Vector3(-0.5f * paper.Size.x, 0f, 0f)));
        Vector3 b = camera.WorldToScreenPoint(paper.Sheet.TransformPoint(new Vector3(0.5f * paper.Size.x, 0f, 0f)));
        return Vector2.Distance(a, b);
    }

    private static bool AnyLifted(List<DeskDocument> papers)
    {
        foreach (DeskDocument p in papers)
            if (p != null && ((float)QaGame.Field(p, "_readNow") > 0f || (bool)QaGame.Field(p, "_pinned") || p.Inspecting))
                return true;
        return false;
    }

    private static IEnumerator Pause(float seconds)
    {
        for (float end = Time.unscaledTime + seconds; Time.unscaledTime < end;)
            yield return null;
    }

    private static IEnumerator DeskViewAssertOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "deskView." + (string.IsNullOrEmpty(step.name) ? "view" : step.name);
        DeskView view = QaGame.Find<DeskView>();
        bool want = step.n != 0;
        bool still = false;
        yield return QaGame.UntilCameraStill(10f, ok => still = ok);
        Camera camera = QaGame.PointerCamera();
        var wrong = new List<string>();
        var detail = new List<string>();
        if (view == null || camera == null)
        {
            runner.Assert(id, "DESK-TOP-VIEW", false, "no desk view or camera", string.Empty);
            yield break;
        }
        if (!still)
            wrong.Add("the camera never settled");
        if (view.IsOn != want)
            wrong.Add($"the view is {(view.IsOn ? "desk" : "office")}, wanted {(want ? "desk" : "office")}");
        if (want)
        {
            float tilt = Vector3.Angle(camera.transform.forward, Vector3.down);
            detail.Add(string.Format(CultureInfo.InvariantCulture, "camera {0:0.00} degrees from straight down", tilt));
            if (tilt > 1f)
                wrong.Add($"{tilt:0.0} degrees from straight down");
            DeskRect mat = DeskLayout.Mat.Rect;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                (float mx, float my) = mat.PointAt(i % 2, i / 2);
                Vector3 s = camera.WorldToScreenPoint(DeskLayout.Frame.Point(new Vector2(mx, my)));
                x0 = Mathf.Min(x0, s.x); x1 = Mathf.Max(x1, s.x); y0 = Mathf.Min(y0, s.y); y1 = Mathf.Max(y1, s.y);
            }
            float share = (x1 - x0) / Screen.width;
            detail.Add(string.Format(CultureInfo.InvariantCulture, "mat {0:0}x{1:0} px = {2:0.0}% of the width, x {3:0}..{4:0}, y {5:0}..{6:0} of {7}x{8}", x1 - x0, y1 - y0, share * 100f, x0, x1, y0, y1, Screen.width, Screen.height));
            if (x0 < -1f || x1 > Screen.width + 1f || y0 < -1f || y1 > Screen.height + 1f)
                wrong.Add("the mat is cut by the screen edge");
            DeskStampTray tray = QaGame.Find<DeskStampTray>();
            foreach (string dater in new[] { "approvedStamp", "deniedStamp" })
            {
                Rect? r = tray != null && QaGame.Field(tray, dater) is Component c ? QaGame.ScreenRect(c.gameObject) : null;
                if (r == null || r.Value.xMin < 0f || r.Value.yMin < 0f || r.Value.xMax > Screen.width || r.Value.yMax > Screen.height)
                    wrong.Add($"{dater} is not whole on the screen");
            }
            bool big = Screen.height >= 1080;
            foreach (DeskDocument paper in DeskPapers())
            {
                FormFrame frame = (FormFrame)QaGame.Field(paper, "_frame");
                float px = SheetWidthPx(paper, camera), old = OldRestWidth(frame, big);
                detail.Add(string.Format(CultureInfo.InvariantCulture, "{0}: {1:0} px wide at rest, {2:0.00} times the old {3:0} px", frame, px, px / old, old));
            }
            runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(id)}_{Screen.width}x{Screen.height}.png"));
            yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");
        }
        runner.Assert(id, "DESK-TOP-VIEW", wrong.Count == 0, $"{Screen.width}x{Screen.height}, view {(view.IsOn ? "desk" : "office")}, {wrong.Count} wrong",
                      string.Join("; ", detail) + (wrong.Count > 0 ? " | WRONG: " + string.Join("; ", wrong) : string.Empty));
    }

    internal static IEnumerator DeskViewClickOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "deskViewClick." + (string.IsNullOrEmpty(step.name) ? "click" : step.name);
        DeskView view = QaGame.Find<DeskView>();
        Camera camera = QaGame.PointerCamera();
        var wrong = new List<string>();
        var detail = new List<string>();
        if (view == null || camera == null)
        {
            runner.Assert(id, "DESK-TOP-VIEW", false, "no desk view or camera", string.Empty);
            yield break;
        }
        yield return QaGame.UntilCameraStill(10f);
        if (view.IsOn)
            wrong.Add("the view was already on");
        List<DeskDocument> papers = DeskPapers();
        bool onPaper = string.Equals(step.text, "paper", System.StringComparison.OrdinalIgnoreCase);
        Vector2 at = default;
        bool found = false;
        if (onPaper)
        {
            foreach (DeskDocument p in papers)
                if (TopPoint(p, camera, out at))
                {
                    found = true;
                    break;
                }
        }
        else
        {
            GameObject catcher = (QaGame.Field(view, "mat") as Component)?.gameObject;
            DeskRect mat = DeskLayout.Mat.Rect;
            for (int k = 0; k < 40 && !found; k++)
            {
                float u = 0.15f + 0.7f * ((k * 7) % 10) / 9f, v = 0.1f + 0.8f * (k / 10) / 3f;
                (float mx, float my) = mat.PointAt(u, v);
                Vector3 s = camera.WorldToScreenPoint(DeskLayout.Frame.Point(new Vector2(mx, my)));
                at = new Vector2(s.x, s.y);
                GameObject hit = QaGame.TopAt(at);
                found = s.z > 0f && at.x > 0f && at.y > 0f && at.x < Screen.width && at.y < Screen.height && hit != null && catcher != null && hit == catcher;
            }
        }
        if (!found)
        {
            runner.Assert(id, "DESK-TOP-VIEW", false, "no point to click", onPaper ? "no paper on top anywhere" : "no bare mat point");
            yield break;
        }
        yield return runner.Input.MoveTo(at, 3);
        yield return runner.Input.Play(QaPaths.Click(at));
        yield return null;
        bool liftedAtOnce = AnyLifted(papers);
        yield return QaGame.Until(() => view.IsOn, 2f, "the desk view");
        bool litLater = false;
        for (int i = 0; i < 20; i++)
        {
            yield return null;
            litLater |= AnyLifted(papers);
        }
        detail.Add($"a click on the {(onPaper ? "paper" : "bare mat")} at ({at.x:0},{at.y:0}): the view {(view.IsOn ? "is" : "is not")} the desk view; a paper lifted or tinted after it: {liftedAtOnce || litLater}");
        if (!view.IsOn)
            wrong.Add("the click did not take the view down");
        // with inspect mode on, the paper under the pointer lifts and tints by hover as before (FEATURES: "In inspect mode the paper under the pointer also lifts"), so the rule holds with it off
        DeskInspect inspect = QaGame.Find<DeskInspect>();
        if ((liftedAtOnce || litLater) && !(inspect != null && inspect.IsOn))
            wrong.Add("the first click lifted or tinted a paper");
        yield return Pause(0.8f);
        runner.Assert(id, "DESK-TOP-VIEW", wrong.Count == 0, $"{Screen.width}x{Screen.height}, {wrong.Count} wrong", string.Join("; ", detail) + (wrong.Count > 0 ? " | WRONG: " + string.Join("; ", wrong) : string.Empty));
    }

    private static IEnumerator DeskViewOfficeOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "deskViewOffice." + (string.IsNullOrEmpty(step.name) ? "office" : step.name);
        DeskView view = QaGame.Find<DeskView>();
        DeskInspect inspect = QaGame.Find<DeskInspect>();
        Camera camera = QaGame.PointerCamera();
        var wrong = new List<string>();
        var detail = new List<string>();
        if (view == null || inspect == null || camera == null)
        {
            runner.Assert(id, "DESK-TOP-VIEW", false, "no desk view, inspect or camera", string.Empty);
            yield break;
        }
        yield return QaGame.UntilCameraStill(10f);
        if (view.IsOn)
            wrong.Add("the view was not the office view");
        List<DeskDocument> papers = DeskPapers();
        int hovered = 0;
        foreach (DeskDocument p in papers)
        {
            if (!TopPoint(p, camera, out Vector2 on))
                continue;
            yield return runner.Input.MoveTo(on, 3);
            bool lifted = false;
            for (float end = Time.unscaledTime + 0.5f; Time.unscaledTime < end;)
            {
                yield return null;
                lifted |= AnyLifted(papers);
            }
            hovered++;
            if (lifted)
                wrong.Add($"{p.name} lifted or tinted under the pointer in the office view");
        }
        detail.Add($"the pointer rested on {hovered} of {papers.Count} desk papers in the office view; PapersOpen {DeskView.PapersOpen}");
        if (DeskView.PapersOpen)
            wrong.Add("PapersOpen is true in the office view");
        yield return runner.Input.MoveTo(new Vector2(Screen.width * 0.5f, Screen.height * 0.03f), 3);
        yield return runner.Input.Tap(Key.Space);
        yield return QaGame.Until(() => view.IsOn, 2f, "SPACE takes the view down");
        detail.Add($"SPACE in the office view: the view {(view.IsOn ? "went down" : "stayed")}, inspect mode {(inspect.IsOn ? "on" : "off")}");
        if (!view.IsOn || !inspect.IsOn)
            wrong.Add("SPACE did not take the view down with inspect mode on");
        yield return QaGame.UntilCameraStill(10f);
        runner.Assert(id, "DESK-TOP-VIEW", wrong.Count == 0, $"{Screen.width}x{Screen.height}, {hovered} papers hovered, {wrong.Count} wrong", string.Join("; ", detail) + (wrong.Count > 0 ? " | WRONG: " + string.Join("; ", wrong) : string.Empty));
    }

    private static IEnumerator DeskViewLiftOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "deskViewLift." + (string.IsNullOrEmpty(step.name) ? "lift" : step.name);
        DeskView view = QaGame.Find<DeskView>();
        Camera camera = QaGame.PointerCamera();
        var wrong = new List<string>();
        var detail = new List<string>();
        if (view == null || camera == null || !view.IsOn)
        {
            runner.Assert(id, "DESK-TOP-VIEW", false, "the desk view is not on", string.Empty);
            yield break;
        }
        yield return QaGame.UntilCameraStill(10f);
        List<DeskDocument> papers = DeskPapers();
        Vector2 away = new Vector2(Screen.width * 0.5f, Screen.height * 0.03f);
        int lifted = 0;
        foreach (DeskDocument paper in papers)
        {
            yield return runner.Input.MoveTo(away, 1);
            yield return Settle(paper, camera);
            if (!TopPoint(paper, camera, out Vector2 on))
            {
                detail.Add($"{paper.name}: no point where it is on top");
                continue;
            }
            Rect rest = SheetRect(paper, camera);
            // an open passport: the click lands on its lower (data) page, so the lift frames that page (part D)
            bool booklet = (FormFrame)QaGame.Field(paper, "_frame") == FormFrame.Booklet;
            if (booklet)
            {
                Vector2 low = new Vector2(rest.center.x, rest.yMin + 0.25f * rest.height);
                GameObject hit = QaGame.TopAt(low);
                if (hit != null && hit.transform.IsChildOf(paper.transform))
                    on = low;
            }
            yield return runner.Input.MoveTo(on, 2);
            yield return runner.Input.Play(QaPaths.Click(on));
            yield return Pause(0.7f);
            float now = (float)QaGame.Field(paper, "_readNow");
            int most = 0;
            foreach (DeskDocument p in papers)
                if ((float)QaGame.Field(p, "_readNow") > 0f)
                    most++;
            if (now < 1f)
            {
                wrong.Add($"{paper.name} did not lift at a plain click (clock {now:0.00})");
                continue;
            }
            lifted++;
            Rect top = SheetRect(paper, camera);
            (float value, float label, _) = LeastCaps(paper, camera);
            runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(id + "_" + papers.IndexOf(paper) + "_" + QaGame.Field(paper, "_frame"))}_{Screen.width}x{Screen.height}.png"));
            yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");
            // the second click, on the lifted paper, puts it back
            yield return runner.Input.Play(QaPaths.Click(top.center));
            yield return Pause(0.7f);
            float afterSecond = (float)QaGame.Field(paper, "_readNow");
            float back = Travel(SheetRect(paper, camera), rest);
            // a click elsewhere puts a lifted paper back too
            yield return runner.Input.MoveTo(on, 2);
            yield return runner.Input.Play(QaPaths.Click(on));
            yield return Pause(0.7f);
            bool liftedAgain = (float)QaGame.Field(paper, "_readNow") >= 1f;
            yield return runner.Input.MoveTo(away, 2);
            yield return runner.Input.Play(QaPaths.Click(away));
            yield return Pause(0.7f);
            float afterElsewhere = (float)QaGame.Field(paper, "_readNow");
            float back2 = Travel(SheetRect(paper, camera), rest);
            detail.Add(string.Format(CultureInfo.InvariantCulture,
                "{0}: rest {1:0}x{2:0} px, lifted {3:0}x{4:0} px, value {5:0.0} px, label {6:0.0} px; second click: clock {7:0.00}, {8:0.0} px from rest; click elsewhere: lifted again {9}, then clock {10:0.00}, {11:0.0} px from rest",
                paper.name, rest.width, rest.height, top.width, top.height, value, label, afterSecond, back, liftedAgain, afterElsewhere, back2));
            if (booklet)
            {
                float bar = Screen.height >= 1080 ? 20f : 15f, labelBar = Screen.height >= 1080 ? 12f : 10f;
                if (value + 1e-3f < bar)
                    wrong.Add($"{paper.name} picked-up passport value {value:0.0} px < {bar}");
                if (label + 1e-3f < labelBar)
                    wrong.Add($"{paper.name} picked-up passport label {label:0.0} px < {labelBar}");
            }
            if (most > 1)
                wrong.Add($"{most} papers lifted at once");
            if (afterSecond > 0f || back > 8f)
                wrong.Add($"{paper.name}: the second click left it lifted ({afterSecond:0.00}) or {back:0.0} px from rest");
            if (!liftedAgain)
                wrong.Add($"{paper.name} did not lift again");
            if (afterElsewhere > 0f || back2 > 8f)
                wrong.Add($"{paper.name}: a click elsewhere left it lifted ({afterElsewhere:0.00}) or {back2:0.0} px from rest");
        }
        if (lifted == 0)
            wrong.Add("no paper lifted");
        runner.Assert(id, "DESK-TOP-VIEW", wrong.Count == 0, $"{Screen.width}x{Screen.height}: {lifted} of {papers.Count} papers lifted at a click, {wrong.Count} wrong",
                      string.Join("; ", detail) + (wrong.Count > 0 ? " | WRONG: " + string.Join("; ", wrong) : string.Empty));
    }

    /// <summary>
    /// G7-lift-cut: a click on each page of the open passport lifts that page whole: its box lies inside the screen with 6 % of the screen's height at the top and 2.5 % of its width at the left and right (lift-fit)
    /// and clear of the bottom band, the other half is cut away (the front half's renderer is off, or the data page is clipped), and the halves
    /// show again once the second click puts the passport back. Asserts <c>liftPageAlone.&lt;name&gt;</c>; a still of each lifted page.
    /// </summary>
    private static IEnumerator LiftPageAloneOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "liftPageAlone." + (string.IsNullOrEmpty(step.name) ? "page" : step.name);
        Camera camera = QaGame.PointerCamera();
        var wrong = new List<string>();
        var detail = new List<string>();
        yield return QaGame.UntilCameraStill(10f);
        Vector2 away = new Vector2(Screen.width * 0.5f, Screen.height * 0.03f);
        int lifted = 0;
        foreach (DeskDocument paper in DeskPapers())
        {
            if ((FormFrame)QaGame.Field(paper, "_frame") != FormFrame.Booklet)
                continue;
            PaperCover cover = (PaperCover)QaGame.Field(paper, "cover");
            foreach (bool upper in new[] { false, true })
            {
                yield return runner.Input.MoveTo(away, 1);
                yield return Settle(paper, camera);
                Rect rest = SheetRect(paper, camera);
                Vector2 on = new Vector2(rest.center.x, rest.yMin + (upper ? 0.75f : 0.25f) * rest.height);
                GameObject hit = QaGame.TopAt(on);
                if (hit == null || !hit.transform.IsChildOf(paper.transform))
                {
                    detail.Add($"{(upper ? "upper" : "lower")} page: the passport is not on top at ({on.x:0},{on.y:0})");
                    continue;
                }
                yield return runner.Input.MoveTo(on, 2);
                yield return runner.Input.Play(QaPaths.Click(on));
                yield return Pause(0.7f);
                string page = upper ? "upper" : "lower";
                if ((float)QaGame.Field(paper, "_readNow") < 1f || !DeskDocument.TryReadBox(out Rect box))
                {
                    wrong.Add($"{page} page did not lift");
                    continue;
                }
                lifted++;
                float half = box.height / 2f, pageMin = upper ? box.center.y : box.yMin;
                float band = (float)QaGame.Field(QaGame.Field(QaGame.Field(paper, "_config"), "readClose"), "bottomMargin") * Screen.height;
                float left = box.xMin, right = Screen.width - box.xMax, top = Screen.height - (pageMin + half), bottom = pageMin - band;
                bool alone = (bool)QaGame.Field(paper, "_alone");
                detail.Add(string.Format(CultureInfo.InvariantCulture, "{0} {1}x{2}: gaps left {3:0.0}, right {4:0.0}, top {5:0.0}, above the band {6:0.0} px; other half cut {7}, front half drawn {8}",
                                         page, Screen.width, Screen.height, left, right, top, bottom, alone, cover != null && cover.FrontShown));
                float margin = 0.06f * Screen.height - 0.5f, side = 0.025f * Screen.width - 0.5f; // lift-fit (the owner, 2026-12-03: "too zoomed in"): 6 % of the height at the top, 2.5 % of the width at each side; was 16 px
                if (left < side || right < side || top < margin || bottom < -0.5f)
                    wrong.Add($"{page} page is not whole inside the screen with a margin (left {left:0.0}, right {right:0.0}, top {top:0.0}, band {bottom:0.0})");
                if (!alone)
                    wrong.Add($"{page} page lifted with the other half still drawn");
                if (!upper && cover != null && cover.FrontShown)
                    wrong.Add("the front half (visa page) is still drawn over the lifted data page");
                runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(id + "_" + page)}_{Screen.width}x{Screen.height}.png"));
                yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");
                yield return runner.Input.Play(QaPaths.Click(box.center));
                yield return Pause(0.7f);
                if ((bool)QaGame.Field(paper, "_alone") || (cover != null && !cover.FrontShown))
                    wrong.Add($"{page} page: the halves did not come back once the passport was put back");
            }
        }
        if (lifted == 0)
            wrong.Add("no passport page lifted");
        runner.Assert(id, "G7-LIFT-CUT", wrong.Count == 0, $"{Screen.width}x{Screen.height}: {lifted} pages lifted, {wrong.Count} wrong",
                      string.Join("; ", detail) + (wrong.Count > 0 ? " | WRONG: " + string.Join("; ", wrong) : string.Empty));
    }

    private static IEnumerator DeskViewRackOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "deskViewRack." + (string.IsNullOrEmpty(step.name) ? "rack" : step.name);
        DeskView view = QaGame.Find<DeskView>();
        Camera camera = QaGame.PointerCamera();
        var wrong = new List<string>();
        var detail = new List<string>();
        yield return QaGame.UntilCameraStill(10f);
        if (view == null || camera == null || !view.IsOn)
        {
            runner.Assert(id, "DESK-TOP-VIEW", false, "the desk view is not on", $"view {(view != null && view.IsOn)}");
            yield break;
        }
        float tilt = Vector3.Angle(camera.transform.forward, Vector3.down);
        detail.Add(string.Format(CultureInfo.InvariantCulture, "camera {0:0.00} degrees from straight down", tilt));
        if (tilt > 1f)
            wrong.Add($"{tilt:0.0} degrees from straight down");
        int daters = 0;
        foreach (DeskDraggable d in Object.FindObjectsByType<DeskDraggable>(FindObjectsInactive.Exclude))
        {
            if (d.GetComponent<DeskDocument>() != null || !IsUnder(d.transform, "StampRack"))
                continue;
            Rect? r = QaGame.ScreenRect(d.gameObject);
            if (r == null)
            {
                wrong.Add($"{d.name} is behind the camera");
                continue;
            }
            daters++;
            Rect b = r.Value;
            detail.Add(string.Format(CultureInfo.InvariantCulture, "{0} at x {1:0}..{2:0}, y {3:0}..{4:0} of {5}x{6}", d.name, b.xMin, b.xMax, b.yMin, b.yMax, Screen.width, Screen.height));
            if (b.xMin < 0f || b.yMin < 0f || b.xMax > Screen.width || b.yMax > Screen.height)
                wrong.Add($"{d.name} is not whole on the screen");
        }
        if (daters < 2)
            wrong.Add($"{daters} daters found, two wanted");
        runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(id)}_{Screen.width}x{Screen.height}.png"));
        yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");
        runner.Assert(id, "DESK-TOP-VIEW", wrong.Count == 0, $"{Screen.width}x{Screen.height}, {daters} daters, {wrong.Count} wrong", string.Join("; ", detail) + (wrong.Count > 0 ? " | WRONG: " + string.Join("; ", wrong) : string.Empty));
    }

    /// <summary>The painted objects desk-view-objects measures (scene names): the scanner, the glasses and their stand, the mat, and the switchboard on the wall.</summary>
    private static readonly string[] ObjectNames = { "Desk_Scanner", "Desk_Glasses", "Desk_GlassesStand", "DeskMat", "Board" };

    /// <summary>
    /// <c>deskViewObjects</c> (desk-view-objects, Saleh 2026-11-07 "Scanner is fading on top view from the right side", 2026-10-28 "glasses
    /// misplaces", "Switchboard isnt visible instead it looks weird from the desk"): in the desk view, after the camera rests, takes a still
    /// and writes the screen box of the painted scanner (body, and with its lid), the glasses, their stand, the mat and the switchboard board.
    /// It asserts the scanner's body, the glasses and the stand lie whole on the screen in the desk view's one framing, however it was
    /// entered (<c>deskViewObjects.&lt;name&gt;</c>); the mat and the board are in the detail.
    /// </summary>
    private static IEnumerator DeskViewObjectsOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "deskViewObjects." + (string.IsNullOrEmpty(step.name) ? "objects" : step.name);
        yield return QaGame.UntilCameraStill(10f);
        var wrong = new List<string>();
        var detail = new List<string>();
        foreach (string n in ObjectNames)
        {
            GameObject go = null;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                if (t.name == n && (n != "Board" || (t.parent != null && t.parent.name.StartsWith("Switchboard on the wall"))))
                    go = t.gameObject;
            // The painted scanner's lid is never drawn (OfficeSceneBinder.PaintScanner), so the scanner is asserted whole without it.
            Rect? r = go != null ? RenderedRect(go) : null;
            if (r == null)
            {
                detail.Add($"{n}: not on the screen or not found");
                if (n != "Board")
                    wrong.Add($"{n} not seen");
                continue;
            }
            Rect b = r.Value;
            detail.Add(string.Format(CultureInfo.InvariantCulture, "{0} x {1:0}..{2:0}, y {3:0}..{4:0} ({5:0} wide) of {6}x{7}", n, b.xMin, b.xMax, b.yMin, b.yMax, b.width, Screen.width, Screen.height));
            if (n != "Board" && n != "DeskMat" && (b.xMin < 0f || b.yMin < 0f || b.xMax > Screen.width || b.yMax > Screen.height))
                wrong.Add($"{n} is cut by the screen edge");
        }
        // The glasses lie inside their tray (wave-f-rests, desk-interaction-55): the glasses' mesh boxes within the stand's span (the tray's inner width) in the desk's frame.
        Transform glasses = null, stand = null;
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (t.name == "Desk_Glasses")
                glasses = t;
            else if (t.name == "Desk_GlassesStand")
                stand = t;
        }
        if (glasses != null && stand != null && DeskLayout.Bound)
        {
            Vector4 g = FrameSpan(glasses), s = FrameSpan(stand);
            detail.Add(string.Format(CultureInfo.InvariantCulture, "glasses frame x {0:0.000}..{1:0.000} y {2:0.000}..{3:0.000} on the stand x {4:0.000}..{5:0.000} y {6:0.000}..{7:0.000}", g.x, g.y, g.z, g.w, s.x, s.y, s.z, s.w));
            if (g.x < s.x - 0.002f || g.y > s.y + 0.002f)
                wrong.Add("the glasses cross a wall of their tray");
        }
        string stillPath = System.IO.Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(id)}_{Screen.width}x{Screen.height}.png");
        runner.Recorder.Still(stillPath);
        yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");
        detail.Add("objects: " + ObjectCrops(stillPath, id));
        runner.Assert(id, "DESK-VIEW-OBJECTS", wrong.Count == 0, $"{Screen.width}x{Screen.height}, {wrong.Count} wrong", string.Join("; ", detail) + (wrong.Count > 0 ? " | WRONG: " + string.Join("; ", wrong) : string.Empty));
    }

    /// <summary>
    /// top-view-objects (Saleh 2026-11-30 "the entire thing was not made for top view you can see so many issues like the bell"): every
    /// desk object the still shows (each enabled renderer under the screen's half in size, text excluded), how it is built (its mesh, shader
    /// and paint) and its screen box; a crop of the still per object goes to stills/objects/. Returns the rows (detail only, no assert).
    /// </summary>
    private static string ObjectCrops(string stillPath, string id)
    {
        Camera cam = QaGame.PointerCamera();
        if (cam == null || !System.IO.File.Exists(stillPath))
            return "no camera or no still";
        var still = new Texture2D(2, 2);
        still.LoadImage(System.IO.File.ReadAllBytes(stillPath));
        float k = still.width / (float)Screen.width;
        string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(stillPath), "objects");
        System.IO.Directory.CreateDirectory(dir);
        var rows = new List<string>();
        var seen = new HashSet<string>();
        foreach (Renderer rd in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (!rd.enabled || !rd.isVisible || rd.GetType().Name.Contains("Text") || rd.GetComponent<TMPro.TMP_Text>() != null || rd is ParticleSystemRenderer)
                continue;
            Rect? box = RenderedRect(rd.gameObject);
            if (box == null)
                continue;
            Rect b = Rect.MinMaxRect(Mathf.Max(0f, box.Value.xMin), Mathf.Max(0f, box.Value.yMin), Mathf.Min(Screen.width, box.Value.xMax), Mathf.Min(Screen.height, box.Value.yMax));
            if (b.width < 4f || b.height < 4f || b.width * b.height > 0.5f * Screen.width * Screen.height)
                continue;
            string name = (rd.transform.parent != null ? rd.transform.parent.name + "/" : string.Empty) + rd.name;
            if (!seen.Add(name))
                name += "#" + seen.Count;
            Material m = rd.sharedMaterial;
            string mesh = rd is SpriteRenderer ? "sprite" : rd.GetComponent<MeshFilter>() is MeshFilter mf && mf.sharedMesh != null ? mf.sharedMesh.name : rd.GetType().Name;
            string paint = m == null ? "no material" : m.shader.name + (m.HasProperty("_Reading") && m.GetFloat("_Reading") > 0.5f ? " reading paint" : string.Empty)
                + (TextureOf(m) is Texture t ? " tex " + t.name : " no texture");
            rows.Add(string.Format(CultureInfo.InvariantCulture, "{0} [{1}; {2}] x {3:0}..{4:0} y {5:0}..{6:0}", name, mesh, paint, b.xMin, b.xMax, b.yMin, b.yMax));
            int x = Mathf.FloorToInt(b.xMin * k), y = Mathf.FloorToInt(b.yMin * k);
            int w = Mathf.Min(still.width - x, Mathf.CeilToInt(b.width * k)), h = Mathf.Min(still.height - y, Mathf.CeilToInt(b.height * k));
            if (w < 2 || h < 2)
                continue;
            var crop = new Texture2D(w, h, TextureFormat.RGB24, false);
            crop.SetPixels(still.GetPixels(x, y, w, h));
            crop.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"{QaRunner.Safe(id + "_" + name)}_{Screen.width}x{Screen.height}.png"), crop.EncodeToPNG());
            Object.Destroy(crop);
        }
        Object.Destroy(still);
        Vector3 p = cam.transform.position, e = cam.transform.eulerAngles;
        return string.Format(CultureInfo.InvariantCulture, "camera at ({0:0.000}, {1:0.000}, {2:0.000}) euler ({3:0.0}, {4:0.0}, {5:0.0}) vfov {6:0.0}; ", p.x, p.y, p.z, e.x, e.y, e.z, cam.fieldOfView)
            + rows.Count + " | " + string.Join(" | ", rows);
    }

    /// <summary>The main texture of <paramref name="m"/>, read only where the shader has one (Material.mainTexture logs an error on a shader with no _MainTex).</summary>
    private static Texture TextureOf(Material m) => m.HasTexture("_MainTex") ? m.GetTexture("_MainTex") : m.HasTexture("_BaseMap") ? m.GetTexture("_BaseMap") : null;

    /// <summary>The span (x min, x max, y min, y max, desk frame) of the mesh boxes under <paramref name="root"/> (the vertices are not readable at runtime).</summary>
    private static Vector4 FrameSpan(Transform root)
    {
        var span = new Vector4(float.MaxValue, float.MinValue, float.MaxValue, float.MinValue);
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(false))
        {
            if (mf.sharedMesh == null || !(mf.GetComponent<Renderer>() is Renderer r) || !r.enabled)
                continue;
            Bounds b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector2 c = DeskLayout.Frame.Local(mf.transform.TransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z)));
                span = new Vector4(Mathf.Min(span.x, c.x), Mathf.Max(span.y, c.x), Mathf.Min(span.z, c.y), Mathf.Max(span.w, c.y));
            }
        }
        return span;
    }

    /// <summary>
    /// <c>scannerLidFrame</c> (scanner-lid-in-frame, Saleh 2026-11-07 "Scanner is fading on top view from the right side"; scanner-lid-paper,
    /// 2026-11-30): for <c>f</c> seconds (a scan's run and the lid's open time after it) every frame measures the painted lid's drawn mesh
    /// boxes on the screen (none: it is never drawn since scanner-lid-paper); takes a still as the scanner's lid stands open (the moment the
    /// painted lid covered the docked paper) and asserts <c>scannerLidFrame.&lt;name&gt;</c>: 0 px of the lid outside the screen at every
    /// frame and the lid cycle ran, and <c>.plate</c>: the lid never past the brass plate.
    /// </summary>
    private static IEnumerator ScannerLidFrameOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string id = "scannerLidFrame." + (string.IsNullOrEmpty(step.name) ? "lid" : step.name);
        Camera cam = QaGame.PointerCamera();
        DeskScanner scanner = QaGame.Find<DeskScanner>();
        Transform lid = null, spring = null;
        foreach (Transform t in scanner != null ? scanner.GetComponentsInChildren<Transform>(true) : new Transform[0])
        {
            if (t.name == DeskPaintedMap.PaintedLid)
                lid = t;
            if (t.name == DeskPaintedMap.Lid)
                spring = t; // the scanner's own lid: hidden under the painting, it still turns on the lid's spring
        }
        if (cam == null || lid == null || spring == null)
        {
            runner.Assert(id, "SCANNER-LID-FRAME", false, "no camera, no painted lid or no lid", string.Empty);
            yield break;
        }
        Quaternion shut = spring.localRotation;
        float worstOut = 0f, bestAngle = 0f;
        int drawn = 0;
        bool stillTaken = false;
        Vector3 plateWorld = ShutRightPoint(cam, lid); // the shut lid's right edge where the bake stood it: the plate does not move, the lid does
        float overPlate = float.MinValue, plateAt = 0f, plateLid = 0f; // the worst lid right edge past the plate edge, both measured in the same frame
        float end = Time.unscaledTime + Mathf.Max(0.5f, step.f);
        while (Time.unscaledTime < end)
        {
            float outside = LidOutside(cam, lid, out Rect rect);
            float angle = Quaternion.Angle(shut, spring.localRotation);
            bestAngle = Mathf.Max(bestAngle, angle);
            if (rect.xMax > rect.xMin)
            {
                drawn++;
                worstOut = Mathf.Max(worstOut, outside);
                float plateNow = cam.WorldToScreenPoint(plateWorld).x + 0.005f * Screen.width;
                if (rect.xMax - plateNow > overPlate)
                {
                    overPlate = rect.xMax - plateNow;
                    plateAt = plateNow;
                    plateLid = rect.xMax;
                }
            }
            if (!stillTaken && !runner.Recorder.StillPending && angle > 0.9f * UiMotion.Knobs.scannerLidAngle)
            {
                runner.Recorder.Still(System.IO.Path.Combine(runner.OutDir, "stills", $"{QaRunner.Safe(id)}_{Screen.width}x{Screen.height}.png"));
                stillTaken = true;
            }
            yield return null;
        }
        yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the still");
        bool opened = bestAngle > 0.9f * UiMotion.Knobs.scannerLidAngle;
        runner.Assert(id + ".plate", "SCANNER-TOP-VIEW", opened && overPlate <= 0f, drawn == 0
            ? string.Format(CultureInfo.InvariantCulture, "{0}x{1}: the painted lid drew in 0 frames", Screen.width, Screen.height)
            : string.Format(CultureInfo.InvariantCulture, "{0}x{1}, {2} frames drawn, worst frame: lid right edge {3:0} px, plate edge {4:0} px (over by {5:0.0})", Screen.width, Screen.height, drawn, plateLid, plateAt, overPlate),
            "every frame the lid draws: its right edge against the shut lid's box grown by 0.5 percent of the screen's width, in the same camera");
        runner.Assert(id, "SCANNER-LID-FRAME", opened && worstOut <= 0.5f, string.Format(CultureInfo.InvariantCulture, "{0}x{1}, lid opened {2:0.0} deg, painted lid drawn in {3} frames, {4:0.0} px outside the frame", Screen.width, Screen.height, bestAngle, drawn, worstOut), string.Empty);
    }

    /// <summary>The corner (world) of <paramref name="lid"/>'s mesh box turned shut that lies furthest right on the screen.</summary>
    private static Vector3 ShutRightPoint(Camera cam, Transform lid)
    {
        if (!lid.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null || lid.parent == null)
            return Vector3.zero;
        Bounds b = mf.sharedMesh.bounds;
        Vector3 best = Vector3.zero;
        float x = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 c = Vector3.Scale(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z), lid.localScale);
            Vector3 w = lid.parent.TransformPoint(lid.localPosition + c);
            if (cam.WorldToScreenPoint(w).x > x)
            {
                x = cam.WorldToScreenPoint(w).x;
                best = w;
            }
        }
        return best;
    }

    /// <summary>How many pixels of <paramref name="lid"/>'s mesh boxes lie outside the screen (0: whole), and their screen rect.</summary>
    private static float LidOutside(Camera cam, Transform lid, out Rect rect)
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        foreach (MeshFilter mf in lid.GetComponentsInChildren<MeshFilter>(false))
        {
            if (mf.sharedMesh == null || !(mf.GetComponent<Renderer>() is Renderer r) || !r.enabled || !r.gameObject.activeInHierarchy) // an inactive root still lists its own renderers
                continue;
            Bounds b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 s = cam.WorldToScreenPoint(mf.transform.TransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z)));
                x0 = Mathf.Min(x0, s.x); y0 = Mathf.Min(y0, s.y); x1 = Mathf.Max(x1, s.x); y1 = Mathf.Max(y1, s.y);
            }
        }
        rect = Rect.MinMaxRect(x0, y0, x1, y1);
        return Mathf.Max(0f, -x0, x1 - Screen.width, -y0, y1 - Screen.height);
    }

    /// <summary>The screen rect of what <paramref name="go"/> draws (its enabled renderers' bounds, no click boxes, text excluded), or null.</summary>
    private static Rect? RenderedRect(GameObject go, string skip = null)
    {
        Camera cam = QaGame.PointerCamera();
        if (cam == null)
            return null;
        bool any = false;
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        foreach (Renderer rd in go.GetComponentsInChildren<Renderer>(false))
        {
            if (!rd.enabled || rd is TextMesh || rd.GetType().Name.Contains("Text") || (skip != null && IsUnder(rd.transform, skip)))
                continue;
            Bounds b = rd.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 s = cam.WorldToScreenPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
                if (s.z <= 0f)
                    continue;
                any = true;
                x0 = Mathf.Min(x0, s.x); y0 = Mathf.Min(y0, s.y); x1 = Mathf.Max(x1, s.x); y1 = Mathf.Max(y1, s.y);
            }
        }
        return any ? Rect.MinMaxRect(x0, y0, x1, y1) : (Rect?)null;
    }

    /// <summary>
    /// The V2 proof (Saleh's recording of 2026-11-30: "the whole desk jumps up and down"): in the desk view the camera never moves for
    /// the pointer. From a settled desk view the pointer crosses to the APPROVED dater and rests on it (f seconds, 1 by default), carries
    /// it out over the bare mat and lets go, rests on the rack again, then carries a desk paper a little way and lets it go. Every frame
    /// is measured against the pose at the start (CameraMoveLog.BeginStill). Asserts <c>deskStill.&lt;name&gt;.shift</c> (the picture
    /// moved at most QaCameraMoves.StillBudgetPx), <c>.fov</c> (the lens changed at most StillBudgetFov degrees) and <c>.focus</c> (no
    /// moving frame under a SlideInFocus window); each also needs the dater and the paper to have been carried.
    /// </summary>
    private static IEnumerator DeskViewStillOp(QaRunner runner, QaStep step)
    {
        string id = "deskStill." + (string.IsNullOrEmpty(step.name) ? "view" : step.name);
        DeskView view = QaGame.Find<DeskView>();
        DeskStampTray tray = QaGame.Find<DeskStampTray>();
        DeskController papers = QaGame.Find<DeskController>();
        Camera camera = QaGame.PointerCamera();
        List<DeskDocument> desk = DeskPapers();
        var dater = tray != null ? QaGame.Field(tray, "approvedStamp") as Component : null;
        if (view == null || !view.IsOn || dater == null || papers == null || camera == null || desk.Count == 0)
        {
            runner.Assert(id + ".shift", "DESK-TOP-VIEW", false, "the desk view is not on, or it has no dater, desk controller or paper", string.Empty);
            yield break;
        }
        yield return QaGame.UntilCameraStill(10f);
        var screen = new Vector2(Screen.width, Screen.height);
        float rest = step.f > 0f ? step.f : 1f;
        yield return runner.Input.MoveTo(screen * 0.5f, 10);
        runner.Cameras.BeginStill();

        Vector2 at = QaGame.ScreenPoint(dater.gameObject) ?? screen * 0.8f;
        yield return runner.Input.MoveTo(at, 30);
        yield return Pause(rest);
        bool daterCarried = false;
        QaPath take = QaPaths.Drag(QaPathKind.Plain, at, at + new Vector2(-0.1f * screen.x, 0f), screen);
        yield return runner.Input.Play(take, i => daterCarried |= i == take.ReleaseIndex - 1 && tray.IsCarrying);
        for (float end = Time.realtimeSinceStartup + 5f; (tray.IsCarrying || tray.IsMoving) && Time.realtimeSinceStartup < end;)
            yield return null;
        at = QaGame.ScreenPoint(dater.gameObject) ?? at;
        yield return runner.Input.MoveTo(at, 30);
        yield return Pause(rest);

        Vector3 onScreen = camera.WorldToScreenPoint(desk[0].Sheet.position);
        Vector2 from = new Vector2(onScreen.x, onScreen.y);
        bool paperCarried = false;
        QaPath lift = QaPaths.Drag(QaPathKind.Plain, from, from + new Vector2(0f, -0.1f * screen.y), screen);
        yield return runner.Input.Play(lift, i => paperCarried |= i == lift.ReleaseIndex - 1 && papers.IsDragging);
        yield return Pause(0.5f);

        CameraMoveLog log = runner.Cameras;
        bool acted = daterCarried && paperCarried && log.StillFrames > 60;
        string seen = $"{log.StillFrames} frames, dater carried {daterCarried}, paper carried {paperCarried}";
        runner.Assert(id + ".shift", "DESK-TOP-VIEW", acted && log.StillMaxShiftPx <= QaCameraMoves.StillBudgetPx, $"{log.StillMaxShiftPx:0.00} px at most ({seen})",
                      $"the picture stays within {QaCameraMoves.StillBudgetPx} px of its start while the pointer crosses the rack, takes a dater and puts it back and lifts a paper");
        runner.Assert(id + ".fov", "DESK-TOP-VIEW", acted && log.StillMaxFovDelta <= QaCameraMoves.StillBudgetFov, $"{log.StillMaxFovDelta:0.000} degrees at most ({seen})",
                      $"the lens stays within {QaCameraMoves.StillBudgetFov} degrees of its start");
        runner.Assert(id + ".focus", "DESK-TOP-VIEW", acted && log.StillFocusFrames == 0, $"{log.StillFocusFrames} moving frames under a SlideInFocus window ({seen})",
                      "no machine near the pointer frames the shot (V2: the framing focus is gone from the desk view)");
    }

    private static bool IsUnder(Transform t, string name)
    {
        for (; t != null; t = t.parent)
            if (t.name == name)
                return true;
        return false;
    }
}
#endif
