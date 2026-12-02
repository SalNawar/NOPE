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

/// <summary>
/// folder-read-lift's rig op. <c>folderReadLift</c> (name): in the desk view, by real clicks of the virtual pointer, lifts the
/// open rulebook folder by a click on its blank page and asserts (<c>folderReadLift.&lt;name&gt;.&lt;part&gt;</c>):
/// <c>lift</c> it is lifted within 0.5 s; <c>xheight</c> the page's body text is at least 14 px x-height at 1080 lines and
/// over (11 px under) on every page kind; <c>onScreen</c> the whole folder box (tabs and right page) is inside the screen and
/// clear of the INSPECT plate; <c>controls</c> a tab, NEXT and a rule row act and the lift holds; <c>pick</c> with inspect on a
/// rule row is picked while lifted and the lift holds; <c>esc</c> Esc puts it down and the desk view stays; <c>rest</c> at rest
/// it is where and as large as before; <c>hover</c> a hover sweep changes nothing; <c>drawn</c> no frame of the lift or the
/// drop draws the folder behind the near plane or off the screen whole; <c>drag</c> a drag from the lifted folder carries it
/// (the lift ends, no frame jumps more than a quarter of the lift's travel). Takes a still of each lifted page kind.
/// Writes folder_read_lift.tsv.
/// </summary>
public static class FolderReadLiftOps
{
    private const string Owner = "FOLDER-READ-LIFT";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register() => QaRunner.RegisterOp("folderReadLift", Op);

    private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);

    private static IEnumerator Secs(float seconds)
    {
        for (float end = Time.unscaledTime + seconds; Time.unscaledTime < end;)
            yield return null;
    }

    private static T Priv<T>(object o, string name) => (T)QaGame.Field(o, name);

    private static float ReadNow(DeskRulebook rb) => (float)QaGame.Field(rb, "_readNow");

    /// <summary>The folder's whole box (its card's collider) on the screen, and whether every corner lies past the near plane.</summary>
    private static Rect Box(DeskRulebook rb, Camera cam, out bool inFront)
    {
        BoxCollider box = Priv<BoxCollider>(rb, "_cardBox");
        Vector3 c = Priv<Vector3>(rb, "_cardCentre"), h = Priv<Vector3>(rb, "_cardSize") / 2f;
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        inFront = true;
        for (int i = 0; i < 8; i++)
        {
            Vector3 s = cam.WorldToScreenPoint(box.transform.TransformPoint(c + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z)));
            inFront &= s.z > cam.nearClipPlane;
            x0 = Mathf.Min(x0, s.x); y0 = Mathf.Min(y0, s.y); x1 = Mathf.Max(x1, s.x); y1 = Mathf.Max(y1, s.y);
        }
        return Rect.MinMaxRect(x0, y0, x1, y1);
    }

    /// <summary>The right page (the sheet every page prints on) on the screen.</summary>
    private static Rect Page(DeskRulebook rb, Camera cam)
    {
        Transform sheet = Priv<GameObject>(rb, "rulesPage").transform.parent;
        Vector2 size = Priv<Vector2>(rb, "sheetSize");
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            Vector3 s = cam.WorldToScreenPoint(sheet.TransformPoint(new Vector3((i & 1) == 0 ? -size.x / 2f : size.x / 2f, 0f, (i & 2) == 0 ? -size.y / 2f : size.y / 2f)));
            x0 = Mathf.Min(x0, s.x); y0 = Mathf.Min(y0, s.y); x1 = Mathf.Max(x1, s.x); y1 = Mathf.Max(y1, s.y);
        }
        return Rect.MinMaxRect(x0, y0, x1, y1);
    }

    /// <summary>The INSPECT plate on the screen, or none while it is hidden.</summary>
    private static Rect? Plate()
    {
        GameObject plate = GameObject.Find("InspectPlate");
        if (plate == null || !plate.activeInHierarchy)
            return null;
        CanvasGroup group = plate.GetComponentInParent<CanvasGroup>();
        return group != null && group.alpha <= 0f ? null : QaGame.ScreenRect(plate);
    }

    /// <summary>The body texts of the page shown: the rules' rows, the papers' rows, the guide's body, the seals' names (and each page's empty line).</summary>
    private static List<TMP_Text> Bodies(DeskRulebook rb)
    {
        var list = new List<TMP_Text>();
        void Rows(string field) { foreach (Clickable c in Priv<Clickable[]>(rb, field)) if (c != null && c.GetComponentInChildren<TMP_Text>() is TMP_Text t) list.Add(t); }
        switch (rb.Page)
        {
            case 0: Rows("rows"); list.Add(Priv<TMP_Text>(rb, "none")); break;
            case 1: Rows("paperRows"); list.Add(Priv<TMP_Text>(rb, "papersNone")); break;
            case 2: list.Add(Priv<TMP_Text>(rb, "guideBody")); break;
            default: list.AddRange(Priv<TMP_Text[]>(rb, "sealNames")); break;
        }
        return list.Where(t => t != null && t.gameObject.activeInHierarchy && t.text.Length > 0).ToList();
    }

    /// <summary>The smallest x-height (screen pixels) of the lines shown of <paramref name="texts"/>; MaxValue for none.</summary>
    private static float LeastXHeight(IEnumerable<TMP_Text> texts, Camera cam)
    {
        float least = float.MaxValue;
        foreach (TMP_Text t in texts)
        {
            t.ForceMeshUpdate(true);
            float em = t.fontSize * 0.1f;
            float xh = t.font != null && t.font.faceInfo.pointSize > 0f ? t.font.faceInfo.meanLine / t.font.faceInfo.pointSize * em : 0.5f * em;
            for (int i = 0; i < t.textInfo.lineCount; i++)
            {
                TMP_LineInfo li = t.textInfo.lineInfo[i];
                if (li.characterCount == 0 || (t.overflowMode == TextOverflowModes.Page && t.textInfo.characterInfo[li.firstCharacterIndex].pageNumber != t.pageToDisplay - 1))
                    continue;
                Vector3 a = cam.WorldToScreenPoint(t.transform.TransformPoint(new Vector3(0f, li.baseline, 0f)));
                Vector3 b = cam.WorldToScreenPoint(t.transform.TransformPoint(new Vector3(0f, li.baseline + xh, 0f)));
                least = Mathf.Min(least, ((Vector2)(b - a)).magnitude);
            }
        }
        return least;
    }

    /// <summary>A screen point where a click presses <paramref name="target"/> (the event system's top hit is it or under it), searched on a grid over <paramref name="within"/>; null when none.</summary>
    private static Vector2? PointOn(GameObject target, Rect within)
    {
        Physics.SyncTransforms();
        for (int j = 1; j < 12; j++)
            for (int i = 1; i < 12; i++)
            {
                var p = new Vector2(Mathf.Lerp(within.xMin, within.xMax, i / 12f), Mathf.Lerp(within.yMin, within.yMax, j / 12f));
                if (p.x < 2f || p.y < 2f || p.x > Screen.width - 2f || p.y > Screen.height - 2f)
                    continue;
                GameObject top = QaGame.TopAt(p);
                if (top != null && (top == target || top.transform.IsChildOf(target.transform)))
                    return p;
            }
        return null;
    }

    private static IEnumerator Op(QaRunner r, QaStep step)
    {
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "lift" : step.name);
        string id = "folderReadLift." + name;
        DeskRulebook rb = QaGame.Find<DeskRulebook>();
        DeskView view = QaGame.Find<DeskView>();
        DeskInspect inspect = QaGame.Find<DeskInspect>();
        Camera cam = QaGame.PointerCamera();
        if (rb == null || cam == null || view == null)
        {
            r.Assert(id + ".found", Owner, false, "no folder, camera or desk view", string.Empty);
            yield break;
        }
        var tsv = new System.Text.StringBuilder();
        bool big = Screen.height >= 1080;
        float bar = big ? 14f : 11f;
        Vector2 away = new Vector2(Screen.width * 0.5f, Screen.height * 0.02f);
        Clickable card = Priv<Clickable>(rb, "card");
        Clickable[] tabs = Priv<Clickable[]>(rb, "tabs"), rows = Priv<Clickable[]>(rb, "rows");
        Clickable next = Priv<Clickable>(rb, "guideNext");
        if (inspect != null && inspect.IsOn)
            inspect.SetOn(false); // the lift by a plain click first; inspect mode for the pick below
        rb.ShowPage(0);
        yield return r.Input.MoveTo(away, 4);
        yield return Secs(1.2f);
        yield return QaGame.UntilCameraStill(8f);

        Rect rest = Box(rb, cam, out _);
        float restX = LeastXHeight(Bodies(rb), cam);
        tsv.AppendLine($"{name}\trest\tbox {F(rest.xMin)},{F(rest.yMin)}-{F(rest.xMax)},{F(rest.yMax)}\txheight {F(restX)}");
        bool drawnOk = true;
        string drawnWhy = string.Empty;
        var lifted = new List<Rect>();

        // ---- lift by a click on the blank page ----
        IEnumerator ClickCard(string why, Action<bool> done)
        {
            Vector2? p = PointOn(card.gameObject, Page(rb, cam));
            if (p == null)
            {
                tsv.AppendLine($"{name}\t{why}\tno blank point on the page");
                done(false);
                yield break;
            }
            yield return r.Input.Play(QaPaths.Click(p.Value));
            done(true);
        }
        IEnumerator Watch(float seconds, List<Rect> into)
        {
            for (float end = Time.unscaledTime + seconds; Time.unscaledTime < end;)
            {
                yield return null;
                Rect b = Box(rb, cam, out bool front);
                into?.Add(b);
                if (!front || b.xMax < 0f || b.yMax < 0f || b.xMin > Screen.width || b.yMin > Screen.height)
                {
                    drawnOk = false;
                    if (drawnWhy.Length == 0) drawnWhy = $"frame {Time.frameCount}: box {b} front {front}";
                }
            }
        }
        bool clicked = false;
        yield return ClickCard("lift", v => clicked = v);
        float liftStart = Time.unscaledTime;
        var up = new List<Rect> { rest };
        while (clicked && ReadNow(rb) < 1f && Time.unscaledTime - liftStart < 0.5f)
        {
            yield return null;
            up.Add(Box(rb, cam, out bool front));
            drawnOk &= front;
        }
        float liftSecs = Time.unscaledTime - liftStart;
        bool isLifted = ReadNow(rb) >= 1f;
        r.Assert(id + ".lift", Owner, isLifted, $"clock {ReadNow(rb):0.00} {liftSecs:0.00} s after the click (clicked {clicked})", "a click on the page lifts the folder within 0.5 s");
        if (!isLifted)
        {
            File.AppendAllText(Path.Combine(r.OutDir, "folder_read_lift.tsv"), tsv.ToString());
            yield break;
        }
        yield return Watch(0.3f, up);
        Rect top = up[up.Count - 1];
        float travel = Mathf.Max(1f, Mathf.Max(Mathf.Abs(top.xMin - rest.xMin), Mathf.Abs(top.yMin - rest.yMin), Mathf.Abs(top.xMax - rest.xMax), Mathf.Abs(top.yMax - rest.yMax)));

        // ---- each page kind: x-height, on screen, a still ----
        var xs = new List<string>();
        var off = new List<string>();
        float leastLifted = float.MaxValue;
        Rect? plate = Plate();
        IEnumerator Look(string kind)
        {
            yield return Secs(0.5f);
            Rect box = Box(rb, cam, out _), page = Page(rb, cam);
            float x = LeastXHeight(Bodies(rb), cam);
            leastLifted = Mathf.Min(leastLifted, x);
            xs.Add($"{kind} {F(x)}");
            if (x < bar) off.Add($"{kind} x-height {F(x)} px < {bar}");
            foreach (TMP_Text t in Bodies(rb))
            {
                Bounds tb = t.textBounds;
                float right = cam.WorldToScreenPoint(t.transform.TransformPoint(new Vector3(tb.max.x, tb.center.y, 0f))).x;
                if (t.textInfo.characterCount > 0 && right > page.xMax + 0.5f)
                    off.Add($"{kind} x-height text '{t.text}' runs past the page ({F(right)} > {F(page.xMax)})");
            }
            foreach ((string what, Rect rc) in new[] { ("folder", box), ("page", page) })
            {
                if (rc.xMin < -0.5f || rc.yMin < -0.5f || rc.xMax > Screen.width + 0.5f || rc.yMax > Screen.height + 0.5f)
                    off.Add($"{kind} {what} {rc} leaves the screen");
                // lift-fit (the owner, 2026-12-03: "too zoomed in"): a clear margin of 6 % of the screen's height at the top, 2.5 % of its width at each side
                float m = 0.06f * Screen.height, side = 0.025f * Screen.width;
                if (rc.xMin < side - 1f || rc.xMax > Screen.width - side + 1f || rc.yMax > Screen.height - m + 1f)
                    off.Add($"{kind} {what} {rc} inside the margin {F(m)} px top, {F(side)} px sides (left {F(rc.xMin)}, right {F(Screen.width - rc.xMax)}, top {F(Screen.height - rc.yMax)})");
                if (plate != null && rc.Overlaps(plate.Value))
                    off.Add($"{kind} {what} {rc} under the INSPECT plate {plate.Value}");
            }
            // lift-fit 2 (the owner: "too zoomed in"): the folder fills at most 72 % of the screen's height and 84 % of its width (its 11 px bar at 1280x1024 needs 84 %)
            if (box.height > 0.72f * Screen.height + 1f || box.width > 0.84f * Screen.width + 1f)
                off.Add($"{kind} folder {F(box.width)}x{F(box.height)} px passes its cap ({F(box.height / Screen.height * 100f)} % of the height, {F(box.width / Screen.width * 100f)} % of the width)");
            tsv.AppendLine($"{name}\t{kind}\tbox {F(box.xMin)},{F(box.yMin)}-{F(box.xMax)},{F(box.yMax)}\tpage {F(page.xMin)},{F(page.yMin)}-{F(page.xMax)},{F(page.yMax)}\txheight {F(x)}");
            r.Recorder.Still(Path.Combine(r.OutDir, "stills", $"lift_{name}_{kind}_{Screen.width}x{Screen.height}.png"));
            yield return QaGame.Until(() => !r.Recorder.StillPending, 10f, "the still");
        }
        var acted = new List<string>();
        var dropped = new List<string>();
        IEnumerator ClickOn(Clickable c, string what, Func<bool> didAct)
        {
            if (c == null || !c.gameObject.activeInHierarchy)
            {
                acted.Add($"{what}: not shown");
                yield break;
            }
            Rect? rc = QaGame.ScreenRect(c.gameObject);
            Vector2? p = rc != null ? PointOn(c.gameObject, rc.Value) : null;
            if (p == null)
            {
                acted.Add($"{what}: no point presses it");
                dropped.Add($"{what} not reached");
                yield break;
            }
            yield return r.Input.Play(QaPaths.Click(p.Value));
            yield return Watch(0.35f, null);
            bool did = didAct();
            acted.Add($"{what}: {(did ? "acted" : "DID NOT ACT")}");
            if (!did) dropped.Add($"{what} did not act");
            if (ReadNow(rb) < 1f) dropped.Add($"the lift dropped at {what}");
        }

        yield return Look("rules");
        if (tabs.Length > 2)
            yield return ClickOn(tabs[2], "the GUIDE tab", () => rb.Page == 2);
        yield return Look("guide");
        int sheetBefore = rb.GuideSheetIndex, subBefore = rb.GuideSub;
        yield return ClickOn(next, "NEXT", () => rb.GuideSheetIndex != sheetBefore || rb.GuideSub != subBefore);
        yield return Look("guide_next");
        if (tabs.Length > 1)
            yield return ClickOn(tabs[1], "the PAPERS tab", () => rb.Page == 1);
        yield return Look("papers");
        if (tabs.Length > 3 && tabs[3] != null && tabs[3].gameObject.activeInHierarchy)
        {
            yield return ClickOn(tabs[3], "the SEALS tab", () => rb.Page == 3);
            yield return Look("seals");
        }
        yield return ClickOn(tabs[0], "the RULES tab", () => rb.Page == 0);
        int ruleClicks = 0;
        Action<int, TravelRuleSO> count = (_, __) => ruleClicks++;
        rb.RowClicked += count;
        Clickable row = rows.FirstOrDefault(c => c != null && c.gameObject.activeInHierarchy);
        yield return ClickOn(row, "a rule row", () => ruleClicks > 0);
        r.Assert(id + ".xheight", Owner, off.All(o => !o.Contains("x-height")), $"{Screen.width}x{Screen.height}: rest {F(restX)} px, lifted least {F(leastLifted)} px (bar {bar})", string.Join("; ", xs) + (off.Count > 0 ? " | " + string.Join("; ", off) : string.Empty));
        r.Assert(id + ".onScreen", Owner, off.All(o => o.Contains("x-height")), $"plate {(plate.HasValue ? plate.Value.ToString() : "hidden")}", off.Count > 0 ? string.Join("; ", off) : "whole folder and right page on the screen, clear of the INSPECT plate");
        r.Assert(id + ".controls", Owner, dropped.Count == 0, string.Join("; ", acted), dropped.Count > 0 ? string.Join("; ", dropped) : "every control acted and the lift held");

        // ---- inspect on: pick a rule row while lifted ----
        dropped.Clear();
        acted.Clear();
        bool picked = false;
        if (inspect != null)
        {
            yield return r.Input.Tap(Key.Space);
            yield return Secs(0.3f);
            ruleClicks = 0;
            yield return ClickOn(row, "a rule row (inspect)", () => inspect.ValueHeld);
            picked = inspect.ValueHeld;
        }
        r.Assert(id + ".pick", Owner, inspect != null && picked && dropped.Count == 0, $"inspect {(inspect != null && inspect.IsOn)}, value held {picked}, clock {ReadNow(rb):0.00}", string.Join("; ", acted.Concat(dropped)));
        rb.RowClicked -= count;

        // ---- Esc: the lift goes down, the view stays (a picked rule stays held) ----
        yield return r.Input.MoveTo(away, 2);
        yield return r.Input.Tap(Key.Escape);
        var down = new List<Rect>();
        yield return Watch(0.6f, down);
        Rect back = Box(rb, cam, out _);
        bool escOk = ReadNow(rb) <= 0f && view.IsOn;
        r.Assert(id + ".esc", Owner, escOk, $"clock {ReadNow(rb):0.00}, desk view {view.IsOn}, value still held {(inspect != null && inspect.ValueHeld)}", "Esc puts the lifted folder down; the view stays");
        float restOff = Mathf.Max(Mathf.Abs(back.xMin - rest.xMin), Mathf.Abs(back.yMin - rest.yMin), Mathf.Abs(back.xMax - rest.xMax), Mathf.Abs(back.yMax - rest.yMax));
        r.Assert(id + ".rest", Owner, restOff <= 2f, $"back {F(restOff)} px off its rest box", $"rest {rest}, after {back}");
        if (inspect != null && inspect.ValueHeld)
            yield return r.Input.Tap(Key.Escape); // the picked rule goes too
        if (inspect != null && inspect.IsOn)
            yield return r.Input.Tap(Key.Space);

        // ---- hover sweep at rest: nothing changes ----
        float hoverMost = 0f, hoverClock = 0f;
        for (int k = 0; k <= 30; k++)
        {
            float t = k / 30f;
            r.Input.Set(new Vector2(Mathf.Lerp(rest.xMin, rest.xMax, t), Mathf.Lerp(rest.yMin, rest.yMax, (k % 6) / 5f)), false);
            yield return null;
            Rect b = Box(rb, cam, out _);
            hoverMost = Mathf.Max(hoverMost, Mathf.Abs(b.width - rest.width), Mathf.Abs(b.height - rest.height));
            hoverClock = Mathf.Max(hoverClock, ReadNow(rb));
        }
        r.Assert(id + ".hover", Owner, hoverMost <= 1f && hoverClock <= 0f, $"size change {F(hoverMost)} px, clock {hoverClock:0.00}", "hover does nothing");

        // ---- drag from the lifted folder: a normal carry ----
        yield return r.Input.MoveTo(away, 2);
        yield return Secs(0.3f);
        bool lifted2 = false;
        yield return ClickCard("lift again", v => lifted2 = v);
        yield return Secs(0.4f);
        string dragNote = "not lifted again";
        bool dragOk = false;
        if (ReadNow(rb) >= 1f)
        {
            Vector2? from = PointOn(card.gameObject, Page(rb, cam));
            if (from != null)
            {
                Vector3 before = rb.transform.position;
                Rect last = Box(rb, cam, out _);
                float most = 0f;
                bool everDragged = false;
                Vector2 to = from.Value + new Vector2(-Screen.width * 0.08f, 0f);
                yield return r.Input.Play(QaPaths.Drag(QaPathKind.Plain, from.Value, to, new Vector2(Screen.width, Screen.height)), _ =>
                {
                    Rect b = Box(rb, cam, out bool front);
                    drawnOk &= front;
                    most = Mathf.Max(most, Mathf.Max(Mathf.Abs(b.xMin - last.xMin), Mathf.Abs(b.yMin - last.yMin), Mathf.Abs(b.xMax - last.xMax), Mathf.Abs(b.yMax - last.yMax)));
                    last = b;
                    everDragged |= rb.Drag != null && rb.Drag.IsDragging;
                });
                yield return Watch(0.8f, null);
                float moved = (rb.transform.position - before).magnitude;
                dragOk = everDragged && ReadNow(rb) <= 0f && moved > 1e-3f && most <= 0.25f * travel;
                dragNote = $"dragged {everDragged}, moved {moved * 100f:0.0} cm, clock after {ReadNow(rb):0.00}, most step {F(most)} px of a lift travel {F(travel)} px";
            }
            else
                dragNote = "no blank point on the lifted page";
        }
        r.Assert(id + ".drag", Owner, dragOk, dragNote, "a drag on the lifted folder carries it: the lift ends, no frame jumps more than a quarter of the lift's travel");
        r.Assert(id + ".drawn", Owner, drawnOk, drawnOk ? "every frame drew the folder" : drawnWhy, "no frame without the folder during the lift, the drop and the drag");
        File.AppendAllText(Path.Combine(r.OutDir, "folder_read_lift.tsv"), tsv.ToString());
    }
}
#endif
