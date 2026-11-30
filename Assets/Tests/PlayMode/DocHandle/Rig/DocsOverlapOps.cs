#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Rig ops of task docs-overlap-highlight (audit items documents-15 and documents-24).
/// <c>paperPairs</c>: the screen rect of the solid of every paper lying on the counter or the desk (not held,
/// not carried, not docked) and the overlap, in px, of each pair; asserts <c>docsOverlap.&lt;name&gt;</c>
/// (no pair overlaps) and writes every pair to docsoverlap.tsv. <c>paperRim</c>: puts the guide's rim on the
/// first booklet and writes, per side, how far the paper's whole
/// solid reaches past the rim's mesh (px, projected vertices; negative: the rim mesh reaches past it) to
/// docsrim.tsv; asserts <c>docsRim.&lt;name&gt;</c> (at most 3 px a side at 1080 p).
/// </summary>
public static class DocsOverlapOps
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("paperPairs", PairsOp);
        QaRunner.RegisterOp("paperRim", RimOp);
        QaRunner.RegisterOp("dropOnPickUp", DropOnPickUpOp);
        QaRunner.RegisterOp("paperStayed", StayedOp);
        QaRunner.RegisterOp("paperClip", ClipOp);
        QaRunner.RegisterOp("liftedClutter", ClutterOp);
        QaRunner.RegisterOp("rulebookTab", TabOp);
    }

    /// <summary>
    /// <c>paperClip</c> (documents-33): per paper lying on the desk (not held, sliding or docked) the lowest solid vertex against the desk plane
    /// (DeskSurface), and per pair the span the two solids share seen from above AND in height (a clip through each other; a paper resting on another
    /// shares no height). Writes docsclip.tsv, asserts <c>docsClip.&lt;name&gt;</c>: no vertex more than 0.5 mm under the desk, no pair through each other by more than 0.5 mm.
    /// With text "seed" the rig first sinks the first paper until its lowest vertex lies <c>f</c> mm (default 2) under the desk plane for the one measurement, then puts it back; the assertion then passes only when the clip is seen (the check must be able to go red).
    /// </summary>
    private static IEnumerator ClipOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "clip" : step.name);
        DeskSurface desk = Object.FindFirstObjectByType<DeskSurface>();
        var papers = new List<(DeskDocument paper, float lo, float hi)>();
        float under = 0f, through = 0f;
        var tsv = new StringBuilder();
        bool seed = step.text == "seed";
        float sink = (step.f > 0f ? step.f : 2f) / 1000f;
        Transform seeded = null;
        float seedShift = 0f;
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
        {
            if (p.Sheet == null || p.Zone != DeskZone.Desk || (p.Drag != null && p.Drag.IsDragging) || p.IsSliding || p.IsDocked)
                continue;
            if (seed && seeded == null && desk != null)
            {
                float low = float.MaxValue;
                foreach (Vector3 v in Verts(p.Sheet, null)) low = Mathf.Min(low, v.y);
                seeded = p.transform;
                seedShift = low - desk.transform.position.y + sink; // the paper's lowest vertex ends `sink` under the plane
                seeded.position += Vector3.down * seedShift;
            }
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (Vector3 v in Verts(p.Sheet, null)) { lo = Mathf.Min(lo, v.y); hi = Mathf.Max(hi, v.y); }
            papers.Add((p, lo, hi));
            float sunk = desk != null ? (desk.transform.position.y - lo) * 1000f : 0f;
            under = Mathf.Max(under, sunk);
            tsv.AppendLine(string.Join("	", name, "desk", p.name + "#" + p.Index + "/" + p.Kind, F(sunk), F((hi - lo) * 1000f)));
        }
        for (int i = 0; i < papers.Count; i++)
            for (int j = i + 1; j < papers.Count; j++)
            {
                float flat = Shared(papers[i].paper.Sheet, papers[j].paper.Sheet) * 1000f;
                float high = (Mathf.Min(papers[i].hi, papers[j].hi) - Mathf.Max(papers[i].lo, papers[j].lo)) * 1000f;
                float both = flat > 0f ? Mathf.Max(0f, high) : 0f;
                through = Mathf.Max(through, both);
                tsv.AppendLine(string.Join("	", name, "pair", papers[i].paper.name + "#" + papers[i].paper.Index, papers[j].paper.name + "#" + papers[j].paper.Index, F(flat), F(high)));
            }
        if (seeded != null)
            seeded.position += Vector3.up * seedShift;
        File.AppendAllText(Path.Combine(runner.OutDir, "docsclip.tsv"), tsv.ToString());
        if (seed)
        {
            runner.Assert("docsClip." + name, "documents-33", seeded != null && under > 0.5f,
                $"seeded: one paper sunk {sink * 1000f:0.0} mm; lowest vertex {under:0.00} mm under the desk plane", "the check goes red on a paper under the desk (passes only when it sees the seed)");
            yield break;
        }
        runner.Assert("docsClip." + name, "documents-33", desk != null && papers.Count > 0 && under <= 0.5f && through <= 0.5f,
            $"{papers.Count} papers on the desk; lowest vertex {under:0.00} mm under the desk plane; worst shared height of two papers over each other {through:0.00} mm", "no paper under the desk, no two papers through each other (0.5 mm)");
    }

    /// <summary>
    /// <c>liftedClutter</c> (documents-27): in the desk view, SPACE (inspect mode) and the pointer on the first paper on the desk lift it to read: asserts
    /// <c>liftedClutter.&lt;name&gt;</c> that the Skip button, the compare strip and the stamp words the lifted paper covers show nothing (alpha 0); then SPACE again and the pointer
    /// away: asserts <c>liftedClutter.&lt;name&gt;.back</c> that they show again.
    /// </summary>
    private static IEnumerator ClutterOp(QaRunner runner, QaStep step)
    {
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "clutter" : step.name);
        DeskDocument paper = null;
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            if (p.Sheet != null && p.Zone == DeskZone.Desk && (paper == null || p.Kind != PaperKind.Booklet))
                paper = p;
        Vector2? on = paper != null ? QaGame.ScreenPoint(paper.gameObject) : null;
        if (on == null)
        {
            runner.Assert("liftedClutter." + name, "documents-27", false, "no paper on the desk to lift", "a paper lies on the desk");
            yield break;
        }
        Vector2 away = new Vector2(Screen.width * 0.5f, Screen.height * 0.03f);
        yield return runner.Input.Tap(UnityEngine.InputSystem.Key.Space);
        yield return runner.Input.MoveTo(on.Value, 1);
        yield return QaGame.Frames(40);
        (bool lifted, float worst, string seen) up = Clutter(false);
        runner.Assert("liftedClutter." + name, "documents-27", up.lifted && up.worst <= 0f && up.seen.Length > 0, $"{paper.name} lifted {up.lifted};{up.seen}", "faded to 0 while a paper is lifted");
        yield return runner.Input.Tap(UnityEngine.InputSystem.Key.Space);
        yield return runner.Input.MoveTo(away, 1);
        yield return QaGame.Frames(40);
        (bool lifted, float worst, string seen) down = Clutter(true);
        runner.Assert("liftedClutter." + name + ".back", "documents-27", !down.lifted && down.worst >= 1f && down.seen.Length > 0, $"lifted {down.lifted};{down.seen}", "shown again when no paper is lifted");
    }

    /// <summary><c>rulebookTab</c> (documents-25): a real click on the folder's tab number <c>n</c> (0 RULES, 1 PAPERS, 2 GUIDE), for a frame recording of the page flip.</summary>
    private static IEnumerator TabOp(QaRunner runner, QaStep step)
    {
        yield return null;
        DeskRulebook rb = Object.FindFirstObjectByType<DeskRulebook>();
        var tabs = rb != null ? typeof(DeskRulebook).GetField("tabs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(rb) as Clickable[] : null;
        Vector2? at = tabs != null && step.n >= 0 && step.n < tabs.Length && tabs[step.n] != null ? QaGame.ScreenPoint(tabs[step.n].gameObject) : null;
        runner.Assert("rulebookTab." + step.n, "documents-25", at != null, at != null ? $"tab {step.n} at {at.Value}" : "no such tab on the screen", "the tab can be clicked");
        if (at != null)
            yield return runner.Input.Play(QaPaths.Click(at.Value, 1)); // a click acts on the release (Clickable); a 1-frame hold puts it one frame after the press, the 1-frame latency limit
    }

    /// <summary>The Skip button's, the compare strip's and the plate words' alpha now: whether a paper is lifted, the highest (or <paramref name="lowest"/>: the lowest) and each.</summary>
    private static (bool lifted, float worst, string seen) Clutter(bool lowest)
    {
        float worst = lowest ? 1f : 0f;
        string seen = "";
        void Take(string what, float alpha)
        {
            worst = lowest ? Mathf.Min(worst, alpha) : Mathf.Max(worst, alpha);
            seen += $" {what} {alpha:0.00};";
        }
        foreach (GuidePrompt g in Object.FindObjectsByType<GuidePrompt>(FindObjectsInactive.Include))
            foreach (UnityEngine.UI.Button b in g.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                if (b.name.ToLowerInvariant().Contains("skip") && b.gameObject.activeInHierarchy && b.TryGetComponent(out CanvasGroup cg))
                    Take("skip", cg.alpha);
        foreach (CompareController c in Object.FindObjectsByType<CompareController>(FindObjectsInactive.Include))
        {
            var bar = typeof(CompareController).GetField("officeBar", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(c) as GameObject;
            if (bar != null)
                Take("strip", bar.TryGetComponent(out CanvasGroup cg) ? cg.alpha : 1f);
        }
        bool lifted = DeskDocument.TryReadBox(out Rect read);
        foreach (DeskStampTray t in Object.FindObjectsByType<DeskStampTray>(FindObjectsInactive.Exclude))
            foreach (TMPro.TextMeshPro w in t.GetComponentsInChildren<TMPro.TextMeshPro>(false))
                if (w.name == "Word" && (!lifted || read.Overlaps(ScreenBox(w)))) // a word beside the lifted paper keeps showing (gp-stamp-faces fault 6, V4); stampPlateWatch asserts it
                    Take("word", w.alpha);
        return (DeskDocument.ReadLifted, worst, seen);
    }

    /// <summary>The word's screen box (pixels, y up) through the main camera, as DeskStampTray's lift rule takes it.</summary>
    private static Rect ScreenBox(TMPro.TextMeshPro word)
    {
        Camera cam = Camera.main;
        Bounds wb = word.GetComponent<MeshRenderer>().bounds;
        Rect on = Rect.MinMaxRect(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
        for (int i = 0; cam != null && i < 8; i++)
        {
            Vector3 p = cam.WorldToScreenPoint(wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)));
            on = Rect.MinMaxRect(Mathf.Min(on.xMin, p.x), Mathf.Min(on.yMin, p.y), Mathf.Max(on.xMax, p.x), Mathf.Max(on.yMax, p.y));
        }
        return on;
    }

    private static DeskDocument _placed;
    private static Vector3 _placedAt;

    /// <summary>
    /// <c>dropOnPickUp</c> (wave-f-rests, documents-15 rest): clicks the Auto-Feed tray (<c>DeskController.FeedStack</c>, the way e2e_run scans), and while the
    /// first paper scans drags another paper onto the place the scanned one will come back to; asserts it lies there (<c>ejectRest.dropped</c>) and, once
    /// the scanned paper is back, that it does not lie over the player's paper (<c>ejectRest.ejectClear</c>). <c>paperStayed</c> then asserts the player's paper did not move (D67).
    /// </summary>
    private static IEnumerator DropOnPickUpOp(QaRunner runner, QaStep step)
    {
        yield return null;
        Camera eye = QaGame.PointerCamera();
        DeskController desk = Object.FindFirstObjectByType<DeskController>();
        var lay = new Dictionary<DeskDocument, Vector3>();
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            if (p.Sheet != null && !p.IsSliding && !p.IsDocked)
                lay[p] = p.transform.position;
        if (desk == null || eye == null || lay.Count < 2)
        {
            runner.Assert("ejectRest.dropped", "docs-overlap", false, $"no desk or {lay.Count} papers", "two papers lie on the desk or the counter");
            yield break;
        }
        // A scan takes 0.8 s, shorter than a drag: the game clock runs slow while the rig works, so the paper is still on the scanner at the release.
        float clock = Time.timeScale;
        Time.timeScale = 0.25f;
        int fed = desk.FeedStack();
        DeskDocument scanned = null;
        int waited = 0;
        while (scanned == null && waited++ < 150)
        {
            foreach (DeskDocument p in lay.Keys)
                if (p != null && p.IsDocked)
                    scanned = p;
            if (scanned == null)
                yield return null;
        }
        DeskDocument other = null;
        foreach (DeskDocument p in lay.Keys)
            if (p != null && p != scanned && !p.IsDocked && !p.IsSliding)
            {
                other = p;
                break;
            }
        Vector2? from = other != null ? QaGame.ScreenPoint(other.gameObject) : null;
        if (scanned == null || other == null || from == null)
        {
            Time.timeScale = clock;
            runner.Assert("ejectRest.dropped", "docs-overlap", false, $"FeedStack took {fed}; no paper reached the scanner in {waited} frames", "a scan starts and a second paper is free to drag");
            yield break;
        }
        Vector3 spot = lay[scanned]; // where the scanned paper comes back to
        Vector3 to = eye.WorldToScreenPoint(spot);
        yield return runner.Input.Play(QaPaths.Drag(QaPathKind.Plain, from.Value, new Vector2(to.x, to.y), new Vector2(Screen.width, Screen.height)));
        _placed = other;
        // The released paper settles first (the slow clock stretches it): its rest is the place to hold it to.
        Vector3 last = other.transform.position;
        for (int still = 0, n = 0; still < 5 && n < 240; n++)
        {
            yield return null;
            still = (other.transform.position - last).sqrMagnitude < 1e-10f ? still + 1 : 0;
            last = other.transform.position;
        }
        _placedAt = other.transform.position;
        Vector3 placed = other.transform.position - spot;
        placed.y = 0f;
        int scanFrames = 0;
        float giveUp = Time.unscaledTime + 40f; // real seconds: the slow clock makes a frame count a poor limit
        while ((scanned.IsDocked || scanned.IsSliding) && Time.unscaledTime < giveUp)
        {
            scanFrames++;
            yield return null;
        }
        bool back = !scanned.IsDocked && !scanned.IsSliding;
        Time.timeScale = clock;
        yield return QaGame.Frames(45);
        Rect ra = Enclose(Verts(scanned.Sheet, null), eye), rb = Enclose(Verts(other.Sheet, null), eye);
        float w = Mathf.Min(ra.xMax, rb.xMax) - Mathf.Max(ra.xMin, rb.xMin), h = Mathf.Min(ra.yMax, rb.yMax) - Mathf.Max(ra.yMin, rb.yMin);
        float overlap = w > 0f && h > 0f ? Mathf.Min(w, h) : 0f;
        float shared = Shared(scanned.Sheet, other.Sheet) * 1000f;
        Vector3 away = scanned.transform.position - spot;
        away.y = 0f;
        runner.Assert("ejectRest.dropped", "docs-overlap", placed.magnitude < 0.10f,
            $"FeedStack took {fed}; paper #{scanned.Index} docked after {waited} frames; the player's paper #{other.Index} lies {placed.magnitude * 100f:0.0} cm from the pick-up place", "the paper lies within 10 cm of the pick-up place (it overlaps the place: a paper is 20 cm or more across)");
        runner.Assert("ejectRest.ejectClear", "docs-overlap", back && shared <= 1f,
            $"the scan ran {scanFrames} frames; the ejected paper #{scanned.Index} lies {away.magnitude * 100f:0.0} cm from the pick-up place and lies {shared:0.0} mm over the player's paper on the desk (screen rectangles: {overlap:0.0} px; ejected {scanned.Zone} {scanned.ZoneSize.x * 100f:0.0} cm wide, the player's {other.Zone} {other.ZoneSize.x * 100f:0.0} cm wide, {placed.x * 100f:0.0} and {placed.z * 100f:0.0} cm from the place)", "the ejected paper does not lie over the player's paper (documents-15)");
    }

    private static IEnumerator StayedOp(QaRunner runner, QaStep step)
    {
        yield return null;
        float moved = _placed != null ? Vector3.Distance(_placed.transform.position, _placedAt) : float.NaN;
        runner.Assert("ejectRest.playerPaperStayed", "docs-overlap", moved < 0.001f, $"the player's paper moved {moved * 1000f:0.0} mm since it was dropped", "D67: the desk never moves a paper after the release");
    }

    private static IEnumerator PairsOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "pairs" : step.name);
        Camera eye = QaGame.PointerCamera();
        var papers = new List<(DeskDocument paper, Rect rect)>();
        float worstMm = 0f;
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            if (p.Sheet != null && (p.Zone == DeskZone.Counter || p.Zone == DeskZone.Desk) && (p.Drag == null || !p.Drag.IsDragging) && !p.IsSliding && !p.IsDocked)
                papers.Add((p, Enclose(Verts(p.Sheet, null), eye)));
        var tsv = new StringBuilder();
        float worst = 0f;
        for (int i = 0; i < papers.Count; i++)
            for (int j = i + 1; j < papers.Count; j++)
            {
                Rect a = papers[i].rect, b = papers[j].rect;
                float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                bool hit = w > 0f && h > 0f;
                worst = Mathf.Max(worst, hit ? Mathf.Min(w, h) : 0f);
                float mm = Shared(papers[i].paper.Sheet, papers[j].paper.Sheet) * 1000f;
                worstMm = Mathf.Max(worstMm, mm);
                tsv.AppendLine(string.Join("\t", name, Screen.width + "x" + Screen.height, papers[i].paper.name + "#" + papers[i].paper.Index + "/" + papers[i].paper.Zone, papers[j].paper.name + "#" + papers[j].paper.Index + "/" + papers[j].paper.Zone, F(hit ? w : 0f), F(hit ? h : 0f), F(mm)));
            }
        File.AppendAllText(Path.Combine(runner.OutDir, "docsoverlap.tsv"), tsv.ToString());
        runner.Assert("docsOverlap." + name, "docs-overlap", worstMm <= 1f, $"{papers.Count} papers, {papers.Count * (papers.Count - 1) / 2} pairs, worst overlap {worstMm:0.0} mm on the desk (screen rectangles: {worst:0.0} px)", "no two papers lie over each other by more than 1 mm");
    }

    private static IEnumerator RimOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "rim" : step.name);
        Camera eye = QaGame.PointerCamera();
        HoverHighlighter rim = Object.FindFirstObjectByType<HoverHighlighter>();
        DeskDocument target = null;
        foreach (DeskDocument p in Object.FindObjectsByType<DeskDocument>(FindObjectsInactive.Exclude))
            if (p.Sheet != null && p.Kind == PaperKind.Booklet)
            {
                target = p;
                break;
            }
        if (target == null || rim == null || eye == null)
        {
            runner.Assert("docsRim." + name, "docs-overlap", false, "no paper or no highlighter", "a booklet lies on the desk");
            yield break;
        }
        Renderer face = target.PaperFace;
        rim.SetGuided(face, eye, target.PaperFaceUpper);
        for (int f = 0; f < 3; f++)
            yield return null;
        var hullVerts = Verts(face.transform, face);
        if (target.PaperFaceUpper != null)
            hullVerts.AddRange(Verts(target.PaperFaceUpper.transform, target.PaperFaceUpper));
        Rect hull = Enclose(hullVerts, eye);
        // the paper's two solids: the data page (Paper) and the cover's front half (Front); the printed layers under them (Fills, Lines) show nothing past a shut cover
        var solid = new List<Vector3>();
        foreach (MeshFilter mf in target.Sheet.GetComponentsInChildren<MeshFilter>(false))
        {
            Renderer rd = mf.GetComponent<Renderer>();
            bool skip = mf.sharedMesh == null || rd == null || !rd.enabled || (mf.name != "Paper" && mf.name != "Front");
            File.AppendAllText(Path.Combine(runner.OutDir, "docsrim_parts.tsv"), string.Join(Tab, name, Screen.width + "x" + Screen.height, mf.name, skip ? "skip" : "solid", skip ? "-" : Enclose(Verts(mf.transform, rd), eye).ToString()) + System.Environment.NewLine);
            if (!skip)
                solid.AddRange(Verts(mf.transform, rd));
        }
        Rect whole = Enclose(solid, eye);
        // per side: how far the whole solid reaches past the rim's mesh (px)
        float l = hull.xMin - whole.xMin, r = whole.xMax - hull.xMax, b = hull.yMin - whole.yMin, t = whole.yMax - hull.yMax;
        float scale = Screen.height / 1080f;
        float worst = Mathf.Max(l, r, b, t) / scale;
        File.AppendAllText(Path.Combine(runner.OutDir, "docsrim.tsv"), string.Join("\t", name, Screen.width + "x" + Screen.height, face.name, F(l), F(r), F(b), F(t)) + "\n");
        runner.Assert("docsRim." + name, "docs-overlap", worst <= 3f, $"{face.name}: the solid reaches past the rim's mesh by left {l:0.0} right {r:0.0} bottom {b:0.0} top {t:0.0} px (worst {worst:0.0} px at 1080 p)", "at most 3 px a side");
    }

    /// <summary>The screen points of every vertex of the meshes under <paramref name="root"/> (only <paramref name="only"/>'s when given).</summary>
    private static List<Vector3> Verts(Transform root, Renderer only)
    {
        if (only != null && root == only.transform)
            return OwnVerts(only);
        var world = new List<Vector3>();
        var buffer = new List<Vector3>();
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(false))
        {
            Renderer r = mf.GetComponent<Renderer>();
            if (mf.sharedMesh == null || r == null || !r.enabled || (only != null && r != only))
                continue;
            mf.sharedMesh.GetVertices(buffer);
            foreach (Vector3 v in buffer)
                world.Add(mf.transform.TransformPoint(v));
        }
        return world;
    }

    private static List<Vector3> OwnVerts(Renderer r)
    {
        var world = new List<Vector3>();
        if (r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
            foreach (Vector3 v in mf.sharedMesh.vertices)
                world.Add(mf.transform.TransformPoint(v));
        return world;
    }

    /// <summary>
    /// How deep two papers lie over each other on the desk (metres, 0 when clear): the smallest shared span along the papers' own edges, seen from above.
    /// The screen rectangles are not the measure: the tilted camera draws a paper as a trapezoid, so the rectangles of two clear papers overlap.
    /// </summary>
    private static float Shared(Transform a, Transform b)
    {
        List<Vector3> va = Verts(a, null), vb = Verts(b, null);
        float least = float.MaxValue;
        foreach (Vector3 edge in new[] { a.right, a.up, a.forward, b.right, b.up, b.forward })
        {
            Vector3 n = Vector3.ProjectOnPlane(edge, Vector3.up);
            if (n.sqrMagnitude < 0.25f)
                continue; // the paper's normal
            n.Normalize();
            float a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
            foreach (Vector3 v in va) { float d = Vector3.Dot(v, n); a0 = Mathf.Min(a0, d); a1 = Mathf.Max(a1, d); }
            foreach (Vector3 v in vb) { float d = Vector3.Dot(v, n); b0 = Mathf.Min(b0, d); b1 = Mathf.Max(b1, d); }
            least = Mathf.Min(least, Mathf.Min(a1, b1) - Mathf.Max(a0, b0));
        }
        return va.Count == 0 || vb.Count == 0 || least == float.MaxValue ? 0f : Mathf.Max(0f, least);
    }

    private static Rect Enclose(List<Vector3> world, Camera eye)
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        foreach (Vector3 w in world)
        {
            Vector3 s = eye.WorldToScreenPoint(w);
            x0 = Mathf.Min(x0, s.x); y0 = Mathf.Min(y0, s.y); x1 = Mathf.Max(x1, s.x); y1 = Mathf.Max(y1, s.y);
        }
        return world.Count == 0 ? default : Rect.MinMaxRect(x0, y0, x1, y1);
    }

    private static readonly string Tab = ((char)9).ToString();

    private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
}
#endif
